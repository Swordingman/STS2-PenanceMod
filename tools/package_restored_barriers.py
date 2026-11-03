"""Pack native Unity frames without discarding additive RGB in zero-alpha pixels."""
import argparse
import json
from pathlib import Path
from PIL import Image,ImageChops
import numpy as np

p=argparse.ArgumentParser()
p.add_argument('--source',type=Path,default=Path('build/barrier_unity_restore/NativeFrames'))
p.add_argument('--out',type=Path,default=Path('PenanceMod/effects/barriers'))
a=p.parse_args();folder=a.out/'baked';folder.mkdir(exist_ok=True)
root='res://PenanceMod/effects/barriers/'
kinds=['loop','loop_high','start','hit','break']
report={}

def visible_bbox(image):
    rgba=np.asarray(image)
    return Image.fromarray(np.max(rgba,axis=2)).getbbox()

for skin in ['Default','Epoque','Snow']:
    frames={};box=None
    for kind in kinds:
        paths=sorted((a.source/f'{skin.lower()}_{kind}').glob('*.png'))
        expected=120 if kind.startswith('loop') else 30 if kind=='hit' else 45
        assert len(paths)==expected,(skin,kind,len(paths),expected)
        seq=[]
        for path in paths:
            with Image.open(path) as im:frame=im.convert('RGBA').copy()
            b=visible_bbox(frame)
            if b:box=b if box is None else (min(box[0],b[0]),min(box[1],b[1]),max(box[2],b[2]),max(box[3],b[3]))
            seq.append(frame)
        if kind.startswith('loop'):
            # Stochastic native particles need a short join for a repeating clip.
            for i in range(8):seq[-8+i]=Image.blend(seq[-8+i],seq[i],i/7.0)
            seq=seq[8:]
        frames[kind]=seq
    assert box,skin
    box=(max(0,box[0]-4),max(0,box[1]-4),min(512,box[2]+4),min(512,box[3]+4))
    width,height=box[2]-box[0],box[3]-box[1]
    lines=['[gd_resource type="SpriteFrames" format=3]','']
    for kind in kinds:lines.append(f'[ext_resource type="Texture2D" path="{root}baked/{skin.lower()}_{kind}.png" id="{kind}"]')
    animations=[];stats={}
    for kind,seq in frames.items():
        atlas=Image.new('RGBA',(width*8,height*((len(seq)+7)//8)))
        refs=[];nonblank=0;additive_pixels=0
        for i,frame in enumerate(seq):
            frame=frame.crop(box);atlas.paste(frame,(i%8*width,i//8*height))
            if visible_bbox(frame):nonblank+=1
            data=np.asarray(frame)
            additive_pixels+=int(np.sum((data[:,:,3]==0)&np.any(data[:,:,:3]>0,axis=2)))
            sid=f'{kind}_{i}'
            lines+=['',f'[sub_resource type="AtlasTexture" id="{sid}"]',f'atlas = ExtResource("{kind}")',f'region = Rect2({i%8*width}, {i//8*height}, {width}, {height})']
            refs.append('{"duration": 1.0, "texture": SubResource("'+sid+'")}')
        dest=folder/f'{skin.lower()}_{kind}.png';atlas.save(dest,optimize=True)
        # Godot's alpha-border fix would overwrite additive RGB where alpha is zero.
        sidecar=Path(str(dest)+'.import')
        if sidecar.exists():
            text=sidecar.read_text(encoding='utf8').replace('process/fix_alpha_border=true','process/fix_alpha_border=false').replace('process/fix_alpha_border = true','process/fix_alpha_border = false')
            sidecar.write_text(text,encoding='utf8')
        animations.append('{"frames": ['+', '.join(refs)+'], "loop": '+('true' if kind.startswith('loop') else 'false')+', "name": &"'+kind+'", "speed": 30.0}')
        stats[kind]={'frames':len(seq),'visible_frames':nonblank,'additive_only_pixels':additive_pixels}
        if kind.startswith('loop'):assert nonblank==len(seq),(skin,kind,'blank loop')
    assert ImageChops.difference(frames['loop'][0],frames['loop'][25]).getbbox(),skin+' motion missing'
    lines+=['','[resource]','animations = ['+',\n'.join(animations)+']']
    (a.out/f'Barrier{skin}Frames.tres').write_text('\n'.join(lines),encoding='utf8')
    offset=((box[0]+box[2])/2-256,(box[1]+box[3])/2-(256+0.8*512/3.5))
    (a.out/f'Barrier{skin}2D.tscn').write_text(f'''[gd_scene load_steps=5 format=3]

[ext_resource type="Script" path="{root}BarrierSprite.gd" id="1"]
[ext_resource type="SpriteFrames" path="{root}Barrier{skin}Frames.tres" id="2"]
[ext_resource type="Shader" path="{root}barrier_premultiplied.gdshader" id="3"]

[sub_resource type="ShaderMaterial" id="Premultiplied"]
shader = ExtResource("3")

[node name="Barrier{skin}2D" type="AnimatedSprite2D"]
material = SubResource("Premultiplied")
sprite_frames = ExtResource("2")
animation = &"loop"
offset = Vector2({offset[0]}, {offset[1]})
script = ExtResource("1")
''',encoding='utf8')
    report[skin]={'source':'Unity native Animator/ParticleSystem + original GPU program translation','alpha':'premultiplied emission/attenuation','default_level':1,'crop':box,'animations':stats}
(folder/'validation.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print(json.dumps(report))

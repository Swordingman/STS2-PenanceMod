from pathlib import Path
import json
from PIL import Image,ImageDraw,ImageFont
import numpy as np

root=Path('PenanceMod/effects/barriers')
report=json.loads((root/'baked/validation.json').read_text())
output=Path('build/barrier_unity_restore');output.mkdir(exist_ok=True)
font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',22)
small=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',17)
names=[('Default','默认'),('Epoque','记叙'),('Snow','偶尔醉陶')]
atlases={}
for skin,label in names:
    for kind in ['loop','loop_high']:atlases[skin,kind]=Image.open(root/f'baked/{skin.lower()}_{kind}.png').convert('RGBA')
result=[];background=np.array([20,23,29])/255
for f in range(0,112,2):
    frame=Image.new('RGB',(1100,760),(20,23,29));draw=ImageDraw.Draw(frame)
    for row,kind in enumerate(['loop','loop_high']):
        for col,(skin,label) in enumerate(names):
            box=report[skin]['crop'];w,h=box[2]-box[0],box[3]-box[1]
            tex=atlases[skin,kind].crop((f%8*w,f//8*h,f%8*w+w,f//8*h+h))
            data=np.asarray(tex,dtype=np.float32)/255
            rgb=np.clip(data[:,:,:3]+background*(1-data[:,:,3:4]),0,1)
            cell=Image.new('RGB',(512,512),(20,23,29))
            cell.paste(Image.fromarray((rgb*255).astype('uint8')),(box[0],box[1]))
            cell=cell.resize((350,350),Image.Resampling.LANCZOS)
            frame.paste(cell,(col*365,row*375+20))
            draw.text((col*365+18,row*375+16),label,font=font,fill='white')
            draw.text((col*365+18,row*375+48),'普通屏障' if row==0 else '强化屏障',font=small,fill=(175,181,195))
    result.append(frame)
result[0].save(output/'restored_preview.png')
result[0].save(output/'restored_preview.gif',save_all=True,append_images=result[1:],duration=67,loop=0,optimize=False)
print(output/'restored_preview.gif')

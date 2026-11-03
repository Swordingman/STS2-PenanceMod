"""Recompile original GLES shader math as HLSL for native Unity capture.

The instructions and render states come from the game bundle. This translates
syntax and vertex semantics; it does not substitute generic dissolve/particle math.
"""
import argparse
import json
from pathlib import Path
import re
import shutil
import sys

p=argparse.ArgumentParser()
p.add_argument('--cache',type=Path,required=True)
p.add_argument('--project',type=Path,default=Path('build/barrier_unity_restore'))
a=p.parse_args();sys.path.insert(0,str(a.cache/'deps'))
import UnityPy,lz4inv,lz4.block
from UnityPy.helpers.CompressionHelper import DECOMPRESSION_MAP
from UnityPy.export.ShaderConverter import ShaderProgram,ConvertSerializedProperties
from UnityPy.streams import EndianBinaryReader
DECOMPRESSION_MAP[4]=lz4inv.decompress_buffer
source_root=Path(__file__).resolve().parent/'barrier_source'
source=json.loads((source_root/'source_data.json').read_text())
needed={m['shader'] for m in source['materials'].values()}
texture_names={v['path']:v['name'] for v in source['textures'].values()}
material_config={'materials':[],'sourceTextures':[]}
texture_env=UnityPy.Environment()
texture_env.load_file(str(a.cache/'judge.ab'))
for f in (a.cache/'bundles').iterdir():texture_env.load_file(str(f))
texture_objects={str(o.path_id):o for o in texture_env.objects if o.type.name=='Texture2D'}
(a.project/'DecodedTextures').mkdir(exist_ok=True)
for key,t in source['textures'].items():
    data=texture_objects[key].read_typetree();settings=data['m_TextureSettings']
    filename=Path(t['path']).name
    shutil.copyfile(source_root/t['path'],a.project/'DecodedTextures'/filename)
    material_config['sourceTextures'].append(dict(name=t['name'],file=filename,linear=data['m_ColorSpace']==0,mipmaps=data.get('m_MipCount',1)>1,filter=settings['m_FilterMode'],wrapU=settings['m_WrapU'],wrapV=settings['m_WrapV']))
material_objects={str(o.path_id):o for o in texture_env.objects if o.type.name=='Material'}
for key,material in source['materials'].items():
    keywords=material_objects[key].read_typetree().get('m_ValidKeywords',[])
    material_config['materials'].append(dict(name=material['name'],shader=material['shader'],keywords=keywords,floats=[dict(name=k,value=v) for k,v in material['floats'].items()],colors=[dict(name=k,value=v) for k,v in material['colors'].items()],textures=[dict(name=k,sourceName=texture_names.get(t['path'],''),scale=t['scale'],offset=t['offset']) for k,t in material['textures'].items()]))
(a.project/'material_restore.json').write_text(json.dumps(material_config),encoding='utf8')
out=a.project/'Assets/RestoredShaders';out.mkdir(exist_ok=True)
blends=['Zero','One','DstColor','SrcColor','OneMinusDstColor','SrcAlpha','OneMinusSrcColor','DstAlpha','OneMinusDstAlpha','SrcAlphaSaturate','OneMinusSrcAlpha']

def field(v,names):
    return '['+v['name']+']' if v['name'] not in ['', '<noninit>'] else names[int(v['val'])]

def body(section):
    m=re.search(r'void main\(\)\s*\{',section);start=m.end();depth=1;end=start
    while depth:
        depth+=(section[end]=='{')-(section[end]=='}');end+=1
    return section[:m.start()],section[start:end-1]

def convert_calls(s):
    ops={'equal':'==','notEqual':'!=','lessThan':'<','greaterThan':'>','lessThanEqual':'<=','greaterThanEqual':'>='}
    while True:
        matches=list(re.finditer(r'\b('+ '|'.join(ops)+r')\(',s))
        if not matches:return s
        m=matches[-1];dep=1;i=m.end();start=i;comma=None
        while dep:
            dep+=(s[i]=='(')-(s[i]==')')
            if s[i]==',' and dep==1:comma=i
            i+=1
        assert comma is not None
        rep='(('+s[start:comma]+') '+ops[m.group(1)]+' ('+s[comma+1:i-1]+'))'
        s=s[:m.start()]+rep+s[i:]

def syntax(s):
    s=re.sub(r'\b(?:highp|mediump|lowp)\b','',s)
    for old,new in [('vec2','float2'),('vec3','float3'),('vec4','float4'),('bvec2','bool2'),('bvec3','bool3'),('bvec4','bool4'),('ivec2','int2'),('ivec3','int3'),('ivec4','int4'),('fract','frac'),('mix','lerp'),('inversesqrt','rsqrt'),('texture','tex2D'),('roundEven','round'),('fma','mad'),('uintBitsToFloat','asfloat'),('floatBitsToUint','asuint')]:
        s=re.sub(r'\b'+old+r'\b',new,s)
    matrices={'unity_ObjectToWorld':'unity_ObjectToWorld','unity_WorldToObject':'unity_WorldToObject','unity_MatrixVP':'UNITY_MATRIX_VP','unity_MatrixV':'UNITY_MATRIX_V','unity_MatrixInvV':'UNITY_MATRIX_I_V','glstate_matrix_projection':'UNITY_MATRIX_P'}
    # _m00_m10_m20_m30 etc: GLSL matrices were emitted as arrays of columns.
    def matrix(m):
        name=matrices[m.group(1)];c=int(m.group(2));return name+'._m0'+str(c)+'_m1'+str(c)+'_m2'+str(c)+'_m3'+str(c)
    s=re.sub(r'hlslcc_mtx4x4(\w+)\[(\d+)\]',matrix,s)
    # GLSL vecN(scalar) replicates; HLSL's explicit vector cast has that meaning.
    while True:
        changed=False
        for m in reversed(list(re.finditer(r'\b(?:float|bool|int)[234]\(',s))):
            depth=1;i=m.end();comma=False
            while depth:
                depth+=(s[i]=='(')-(s[i]==')')
                if s[i]==',' and depth==1:comma=True
                i+=1
            if not comma:
                typ=s[m.start():m.end()-1]
                s=s[:m.start()]+'('+typ+')('+s[m.end():i-1]+')'+s[i:]
                changed=True;break
        if not changed:break
    return convert_calls(s)

def translate(code):
    vert,frag=code.split('#ifdef FRAGMENT',1)
    vh,vb=body(vert);fh,fb=body(frag)
    inputs=re.findall(r'^in\s+(?:(?:highp|mediump|lowp)\s+)?(\w+)\s+(in_\w+)\s*;',vh,re.M)
    outputs=re.findall(r'^out\s+(?:(?:highp|mediump|lowp)\s+)?(\w+)\s+(vs_\w+)\s*;',vh,re.M)
    uniforms={name:typ for typ,name in re.findall(r'\buniform\s+(?:(?:highp|mediump|lowp)\s+)?(\w+)\s+(_\w+)\s*;',vh+'\n'+fh,re.M)}
    builtins={'_Time','_SinTime','_CosTime','_WorldSpaceCameraPos','_ProjectionParams','_ScreenParams','_ZBufferParams'}
    declarations='\n'.join(syntax(typ)+' '+name+';' for name,typ in uniforms.items() if name not in builtins)
    vlocals='\n'.join(re.findall(r'^(?:(?:highp|mediump|lowp)\s+)?(?:vec[234]|bvec[234]|ivec[234]|float|int|bool)\s+u_xlat\w+\s*;',vh,re.M))
    flocals='\n'.join(re.findall(r'^(?:(?:highp|mediump|lowp)\s+)?(?:vec[234]|bvec[234]|ivec[234]|float|int|bool)\s+u_xlat\w+\s*;',fh,re.M))
    semantics={'POSITION0':'POSITION','NORMAL0':'NORMAL','TANGENT0':'TANGENT','COLOR0':'COLOR'}
    struct_in='struct Input {\n'+'\n'.join(f'{syntax(t)} {n} : {semantics.get(n[3:],n[3:])};' for t,n in inputs)+'\n};'
    struct_out='struct Output { float4 pos:SV_POSITION;\n'+'\n'.join(f'{syntax(t)} {n} : {n[3:]};' for t,n in outputs)+'\n};'
    for t,n in inputs:vb=re.sub(r'\b'+n+r'\b','v.'+n,vb)
    for t,n in outputs:
        vb=re.sub(r'\b'+n+r'\b','o.'+n,vb)
        fb=re.sub(r'\b'+n+r'\b','i.'+n,fb)
    vb=vb.replace('gl_Position','o.pos').replace('return;','return o;')
    fb=fb.replace('return;','return result;')
    targets=set(re.findall(r'\bSV_Target\d*\b',fb))
    assert len(targets)==1,targets
    fb=re.sub(r'\b'+next(iter(targets))+r'\b','result',fb)
    return '\n'.join([declarations,struct_in,struct_out,'Output vert(Input v) { Output o;',syntax(vlocals+vb),'}','float4 frag(Output i):SV_Target { float4 result;',syntax(flocals+fb),'}'])

manifest=[]
for ob in UnityPy.load(str(a.cache/'bundles/[uc]shaders.ab')).objects:
    if ob.type.name!='Shader':continue
    shader=ob.read();name=shader.m_ParsedForm.m_Name
    if name not in needed:continue
    raw=ob.read_typetree();state=raw['m_ParsedForm']['m_SubShaders'][0]['m_Passes'][0]['m_State'];blend=state['rtBlend0']
    platform=shader.platforms.index(9)
    buffers=[]
    for off,cl,dl in zip(shader.offsets[platform],shader.compressedLengths[platform],shader.decompressedLengths[platform]):
        buffers.append(lz4.block.decompress(bytes(shader.compressedBlob[off:off+cl]),uncompressed_size=dl))
    programs=ShaderProgram(EndianBinaryReader(b''.join(buffers),endian='<'),ob.version).m_SubPrograms
    variants=[(s.m_Keywords,s.m_ProgramCode.decode('utf8')) for s in programs if s.m_ProgramCode.startswith(b'#ifdef VERTEX')]
    assert variants,name
    keywords=sorted({k for ks,code in variants for k in ks})
    code=''
    for i,(ks,program) in enumerate(sorted(variants,key=lambda x:len(x[0]),reverse=True)):
        if keywords:
            cond=' && '.join('defined('+k+')' if k in ks else '!defined('+k+')' for k in keywords)
            code+= ('#if ' if i==0 else '#elif ')+cond+'\n'
        code+=translate(program)+'\n'
    if keywords:code+='#endif\n'
    render='\n'.join(['Blend '+field(blend['srcBlend'],blends)+' '+field(blend['destBlend'],blends)+', '+field(blend['srcBlendAlpha'],blends)+' '+field(blend['destBlendAlpha'],blends),'ZWrite '+field(state['zWrite'],['Off','On']),'ZTest '+field(state['zTest'],['Off','Never','Less','Equal','LEqual','Greater','NotEqual','GEqual','Always']),'Cull '+field(state['culling'],['Off','Front','Back'])])
    pragmas='\n'.join('#pragma multi_compile __ '+k for k in keywords)
    clock='float4 _CaptureTime;\n#define _Time _CaptureTime\n'
    output=f'Shader "Restored/{name}" {{\n'+ConvertSerializedProperties(shader.m_ParsedForm.m_PropInfo)+'\nSubShader { Tags {"Queue"="Transparent" "RenderType"="Transparent"} Pass {\n'+render+'\nCGPROGRAM\n#pragma vertex vert\n#pragma fragment frag\n#pragma target 3.0\n'+pragmas+'\n#include "UnityCG.cginc"\n'+clock+code+'\nENDCG\n}}}\n'
    filename=re.sub(r'[^A-Za-z0-9_-]','_',name)+'.shader'
    (out/filename).write_text(output,encoding='utf8')
    manifest.append(dict(original=name,path=filename,variants=len(variants),keywords=keywords,render_state=render))
(a.project/'shader_restoration.json').write_text(json.dumps(manifest,indent=2),encoding='utf8')
print('Translated original GPU programs:',len(manifest))

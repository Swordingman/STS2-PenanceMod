"""Prepare native Unity capture project from the original judge bundles.

Preserves AnimatorControllers, AnimationClips, ParticleSystems and shader bytecode.
Only the serialized UV-driver components are rebuilt as managed scripts.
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
a=p.parse_args()
sys.path.insert(0,str(a.cache/'deps'))
import UnityPy,lz4inv
from UnityPy.helpers.CompressionHelper import DECOMPRESSION_MAP
DECOMPRESSION_MAP[4]=lz4inv.decompress_buffer
repo=Path(__file__).resolve().parents[1]
target=a.project
(target/'Bundles').mkdir(parents=True,exist_ok=True)
env=UnityPy.Environment()
for source in [a.cache/'judge.ab',*list((a.cache/'bundles').iterdir())]:
    dst=target/'Bundles'/source.name
    if not dst.exists():
        single=UnityPy.load(str(source))
        dst.write_bytes(next(iter(single.files.values())).save(packer='lz4'))
    env.load_file(str(source))
objects={o.path_id:o for o in env.objects}
root=next(f for f in env.assets if any(o.type.name=='GameObject' for o in f.objects.values()))
components={}
schemas={}
def walk(goid,path,records):
    go=root.objects[goid].read_typetree()
    for c in go['m_Component']:
        ob=root.objects[c['component']['m_PathID']]
        if ob.type.name=='MonoBehaviour':
            d=ob.read_typetree(); script=objects[d['m_Script']['m_PathID']].read()
            name=script.m_Namespace+'.'+script.m_ClassName
            schemas[name]=ob.serialized_type.node
            records.append(dict(path=path,type=name,data=d))
        if ob.type.name=='Transform':transform=ob.read_typetree()
    for c in transform['m_Children']:
        child=root.objects[c['m_PathID']].read_typetree()['m_GameObject']['m_PathID']
        name=root.objects[child].read_typetree()['m_Name']
        walk(child,path+'/'+name if path else name,records)
for path,ref in env.container.items():
    if '/judge_shield_' in path:
        records=[];walk(ref.path_id,'',records)
        components[path.split('/')[-1].replace('.prefab','')]=records
(target/'components.json').write_text(json.dumps(components,default=lambda x:list(x)),encoding='utf8')

shutil.copytree(repo/'tools/unity_barrier_capture',target/'Assets',dirs_exist_ok=True)
runtime=target/'Assets/Runtime';runtime.mkdir(exist_ok=True)
for name,tree in schemas.items():
    namespace,classname=name.rsplit('.',1)
    if classname in ['FxUVTweenerAdvance','FxUVRotation']:continue
    structs={}
    def cs_type(node):
        t=node.m_Type
        if t=='string':return 'string'
        if t in ['float','int','bool']:return t
        if t=='UInt8':return 'bool'
        if t in ['Vector2f','Vector3f','Vector4f']:return t[:-1]
        if t.startswith('PPtr<'):return t[5:-1].replace('$','')
        array=next((c for c in node.m_Children if c.m_Type=='Array'),None)
        if array:return cs_type(array.m_Children[1])+'[]'
        if t not in structs:
            structs[t]=[]
            structs[t]=[f'public {cs_type(c)} {c.m_Name};' for c in node.m_Children]
        return t
    fields=[f'public {cs_type(c)} {c.m_Name};' for c in tree.m_Children if not c.m_Name.startswith('m_')]
    nested='\n'.join('[Serializable] public class '+t+' { '+' '.join(fields)+' }' for t,fields in structs.items())
    code='using System; using UnityEngine;\nnamespace '+namespace+' { public class '+classname+' : MonoBehaviour {\n'+nested+'\n'+'\n'.join(fields)+'\n} }\n'
    (runtime/(classname+'.cs')).write_text(code,encoding='utf8')
(target/'ProjectSettings').mkdir(exist_ok=True)
(target/'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: 2022.3.61t5\n')
(target/'Packages').mkdir(exist_ok=True)
(target/'Packages/manifest.json').write_text(json.dumps({'dependencies':{f'com.unity.modules.{m}':'1.0.0' for m in ['particlesystem','animation','imageconversion','assetbundle']}}))
print('Prepared original components:',', '.join(schemas))

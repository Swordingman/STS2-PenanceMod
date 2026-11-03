"""Convert the PRTS judge bundle to portable Godot mesh/material source data.

Requires UnityPy, lz4inv, Pillow and requests; dependencies/cache stay outside repo.
"""
import argparse
import concurrent.futures
import hashlib
import io
import json
from pathlib import Path
import sys
import zipfile

parser = argparse.ArgumentParser()
parser.add_argument('--cache', type=Path, required=True)
parser.add_argument('--out', type=Path, default=Path('tools/barrier_source'))
args = parser.parse_args()
sys.path.insert(0, str(args.cache / 'deps'))
import UnityPy
import lz4inv
import requests
from UnityPy.helpers.CompressionHelper import DECOMPRESSION_MAP
from UnityPy.helpers.MeshHelper import MeshHandler
DECOMPRESSION_MAP[4] = lz4inv.decompress_buffer
BASE = 'https://torappu.prts.wiki'
args.out.mkdir(parents=True, exist_ok=True)
bundles = json.loads((args.cache / 'idx.json').read_text(encoding='utf-8-sig'))['bundles']
root_info = next(b for b in bundles if b['name'] == 'battle/prefabs/effects/judge.ab')
cache_dir = args.cache / 'bundles'
cache_dir.mkdir(exist_ok=True)

def download(name):
    local = cache_dir / (name.replace('/', '_').replace('#', '_'))
    if local.exists():
        return local
    info = requests.get(BASE + '/api/v1/bundle', params={'path': name, 'version': 366, 'limit': 100}, timeout=60).json()
    info = next(x for x in info['bundles'] if x['path'] == name)
    h = info['fileHash']
    response = requests.get(f'{BASE}/storage/{h[:2]}/{h[2:4]}/{h[4:]}', timeout=180)
    response.raise_for_status()
    with zipfile.ZipFile(io.BytesIO(response.content)) as z:
        data = z.read(name)
    assert hashlib.sha256(data).hexdigest() == h
    local.write_bytes(data)
    print('Downloaded', name, len(data), flush=True)
    return local

names = [bundles[i]['name'] for i in root_info['directDependencies'] if 'overseas/' not in bundles[i]['name']]
with concurrent.futures.ThreadPoolExecutor(max_workers=5) as pool:
    files = list(pool.map(download, names))
env = UnityPy.Environment()
env.load_file(str(args.cache / 'judge.ab'))
for f in files:
    env.load_file(str(f))
root_file = next(f for f in env.assets if any(o.type.name == 'GameObject' for o in f.objects.values()))
objects = root_file.objects

def resolve(ref, owner=root_file):
    if not ref['m_PathID']:
        return None
    if not ref['m_FileID']:
        return owner.objects[ref['m_PathID']]
    name = owner.externals[ref['m_FileID']-1].path.split('/')[-1].lower()
    file = next((f for f in env.assets if f.name.lower() == name), None)
    if file is None:
        raise RuntimeError(f'Missing external {name}')
    return file.objects[ref['m_PathID']]

meshes = {}
materials = {}
textures = {}
def texture(ref, owner):
    obj = resolve(ref, owner)
    if obj is None:
        return ''
    key = str(obj.path_id)
    if key not in textures:
        d = obj.read()
        dest = f'textures/{key}.png'
        (args.out / 'textures').mkdir(exist_ok=True)
        d.image.save(args.out / dest)
        textures[key] = {'name': d.m_Name, 'path': dest}
    return textures[key]['path']

def material(ref, owner=root_file):
    obj = resolve(ref, owner)
    if obj is None:
        return ''
    key = str(obj.path_id)
    if key in materials:
        return key
    d = obj.read_typetree()
    p = d['m_SavedProperties']
    shader = resolve(d['m_Shader'], obj.assets_file)
    shader_name = shader.read().m_ParsedForm.m_Name if shader else ''
    m = dict(name=d['m_Name'], shader=shader_name, floats=dict(p['m_Floats']), colors=dict(p['m_Colors']), textures={})
    materials[key] = m
    for name,t in p['m_TexEnvs']:
        m['textures'][name] = dict(path=texture(t['m_Texture'],obj.assets_file), scale=t['m_Scale'], offset=t['m_Offset'])
    return key

def mesh(ref):
    if ref['m_FileID'] and 'default resources' in root_file.externals[ref['m_FileID']-1].path:
        return 'builtin_' + str(ref['m_PathID'])
    obj = resolve(ref)
    if obj is None:
        return ''
    key = str(obj.path_id)
    if key not in meshes:
        h = MeshHandler(obj.read()); h.process()
        meshes[key] = dict(vertices=h.m_Vertices, uv=h.m_UV0, colors=h.m_Colors, triangles=[t for surface in h.get_triangles() for t in surface])
    return key

def node(goid):
    go = objects[goid].read_typetree()
    cs = {objects[c['component']['m_PathID']].type.name: objects[c['component']['m_PathID']].read_typetree() for c in go['m_Component']}
    t = cs['Transform']
    n = dict(name=go['m_Name'], active=bool(go['m_IsActive']), position=t['m_LocalPosition'], rotation=t['m_LocalRotation'], scale=t['m_LocalScale'], children=[])
    if 'MeshFilter' in cs:
        n['mesh'] = mesh(cs['MeshFilter']['m_Mesh'])
        n['materials'] = [material(m) for m in cs['MeshRenderer']['m_Materials']]
    if 'ParticleSystem' in cs:
        n['particle'] = cs['ParticleSystem']
        n['particle_renderer'] = cs['ParticleSystemRenderer']
        n['materials'] = [material(m) for m in cs['ParticleSystemRenderer']['m_Materials']]
    for c in t['m_Children']:
        n['children'].append(node(objects[c['m_PathID']].read_typetree()['m_GameObject']['m_PathID']))
    return n

scenes = {}
for path,ref in env.container.items():
    if '/judge_shield_' in path:
        name = path.split('/')[-1].replace('.prefab','').replace('#','_')
        scenes[name] = node(ref.path_id)
out = dict(meshes=meshes, materials=materials, scenes=scenes, textures=textures)
(args.out / 'source_data.json').write_text(json.dumps(out, separators=(',',':')),encoding='utf8')
print('Converted:', len(scenes), 'prefabs,',len(meshes),'meshes,',len(materials),'materials,',len(textures),'textures')

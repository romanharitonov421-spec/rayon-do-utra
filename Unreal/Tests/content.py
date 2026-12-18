"""Cross-check the exported art, portal membership, animations and runtime effects."""
import json
from pathlib import Path
import math
import struct
import subprocess
import tempfile

root=Path(__file__).resolve().parents[1]
folder=root/'Content/FlightDeck'

def document(name):
    with (folder/(name+'.glb')).open('rb') as f:
        magic,version,length,jlen,jtype=struct.unpack('<5I',f.read(20))
        assert magic==0x46546c67 and version==2 and length==(folder/(name+'.glb')).stat().st_size
        assert jtype==0x4e4f534a
        obj=json.loads(f.read(jlen))
        blen,btype=struct.unpack('<II',f.read(8))
        assert btype==0x004e4942 and length==28+jlen+blen
        assert len(obj['buffers'])==1 and obj['buffers'][0]['byteLength']==blen
        for item in obj['bufferViews']:
            assert 0<=item.get('byteOffset',0)<blen and item.get('byteOffset',0)+item['byteLength']<=blen
        for image in obj['images']:
            assert 'uri' not in image and 'bufferView' in image
        return obj

guard=document('Guard88')
lib=document('Phoenix')
plan=json.loads((folder/'ship.json').read_text(encoding='utf-8'))
stage=json.loads((folder/'stage.json').read_text(encoding='utf-8'))
assert len(guard['skins'])==1 and len(guard['skins'][0]['joints'])==16
assert {x['name'] for x in guard['animations']}=={'Stand','Walk','Scan'} | {
    prefix+gun+suffix for prefix in ('','Kneel') for gun in ('Rifle','Blade','Pistol') for suffix in ('','Walk')}
for clip in guard['animations']:
    assert len(clip['channels'])==17
    for sampler in clip['samplers']:
        assert guard['accessors'][sampler['input']]['count']==guard['accessors'][sampler['output']]['count']
assert len(stage['meshes'])==len(lib['meshes'])
for name,idx in stage['meshes'].items():
    assert lib['meshes'][idx]['name']==name
    assert lib['nodes'][idx]['name']==name and lib['nodes'][idx]['mesh']==idx

models=set(stage['meshes'])
for asset in ('hatch','ok','denied','wait','lamp','guide','skiff','shuttle','pad','box','cell',
              'boltRed','boltBlue','ring','spark','warning','guard','scope','fault','planet','tactical'):
    assert asset in models,asset
for kind,first,last in [('held',0,4),('gun',0,4),('bot',0,5),('helmet',1,2),('model',1,2),('pack',1,2),
                         ('dress',1,4),('finish',1,3),('rank',2,7),('job',1,6),('division',1,5),('optic',1,4),
                         ('badge',3,5),('medal',1,5),('trim',1,2),('rig',1,2),('pauldron',1,2)]:
    assert all(kind+str(i) in models for i in range(first,last+1)),kind
assert all(f'stripe{i}_{j}' in models for i in range(5) for j in range(3))
assert plan['version']==1 and len(plan['cells'])==119 and len(plan['gates'])==117
for item in stage['objects']+stage['lights']:
    assert item['level']==(-1 if item['section']==-1 else plan['cells'][item['section']]['level'])
    assert all(math.isfinite(item[k]) for k in ('x','y','z'))
    if 'model' in item:assert item['model'] in models
for i in [-1]+list(range(len(plan['cells']))):
    assert any(node['section']==i for node in stage['lights']),('no lights',i)
    assert any(node['section']==i and node['model'].startswith('slab') for node in stage['objects']),('no floor',i)
for gate in plan['gates']:
    signs=[node for node in stage['objects'] if node['model']=='sign'+str(gate['id'])]
    assert len(signs)==2 and {node['section'] for node in signs}=={gate['a'],gate['b']}
    for side in signs:
        cell=plan['cells'][side['section']]
        axis=math.radians(side['yaw'])
        assert (cell['x']-side['x'])*math.cos(axis)+(cell['y']-side['y'])*math.sin(axis)>0
for prop in plan['fixtures']:
    assert any(node['section']==prop['cell'] and node['model']==prop['model'] and node['x']==prop['x']
               and node['y']==prop['y'] for node in stage['objects'])
for name in ['switch','step','blade','lift','cell','impact','hatch','fire']:
    samples=(folder/'Effects'/(name+'.pcm')).read_bytes()
    assert 480<len(samples)<=48000 and len(samples)%2==0
    peak=max(abs(i[0]) for i in struct.iter_unpack('<h',samples))
    assert 4000<peak<30000
with tempfile.TemporaryDirectory() as test:
    sample=Path(test)/'expected.json'
    host=root/'Runtime/PhoenixHost.dll'
    subprocess.run(['dotnet',str(host),'--layout',str(sample)],check=True)
    assert sample.read_bytes()==(folder/'ship.json').read_bytes(),'exported plan out of date'
print(f'PASS art | {len(models)} meshes, {len(stage["objects"])} placements, 117 sign pairs, {len(plan["fixtures"])} fixtures, 15 motions, 8 effects')

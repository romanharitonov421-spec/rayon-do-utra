"""Check both engine handoffs using Python's standard library."""
from pathlib import Path
import json
import re
import struct
import unittest

root = Path(__file__).resolve().parents[1]
assets = root / 'Assets'
folder = assets / 'models/phoenix/guard'


def read_glb(name):
    data = (root / 'Godot' / name).read_bytes()
    magic, version, length, size, kind = struct.unpack_from('<4sIII4s', data)
    if (magic, version, length, kind) != (b'glTF', 2, len(data), b'JSON'):
        raise ValueError(f'Invalid glTF 2 binary: {name}')
    return json.loads(data[20:20+size])


class FieldAssets(unittest.TestCase):
    def test_self_contained_scenes(self):
        for name in ['bay.glb', 'guard.glb']:
            model = read_glb(name)
            self.assertTrue(model['meshes'] and model['images'])
            self.assertTrue(all('bufferView' in i and 'uri' not in i for i in model['images']))
            self.assertTrue(all('uri' not in buf for buf in model['buffers']))

    def test_guard_motion(self):
        model = read_glb('guard.glb')
        joints = model['skins'][0]['joints']
        self.assertEqual(len(joints), 16)
        self.assertEqual({a['name'] for a in model['animations']}, {'Stand','Walk','Scan'})
        for clip in model['animations']:
            targets = [c['target'] for c in clip['channels']]
            self.assertEqual({t['node'] for t in targets if t['path']=='rotation'}, set(joints))
        for section in model['meshes'][0]['primitives']:
            self.assertTrue({'POSITION','NORMAL','TEXCOORD_0','TANGENT','JOINTS_0','WEIGHTS_0'} <= section['attributes'].keys())

    def test_modeldoc(self):
        mesh = read_glb('guard.glb')
        doc = (folder / 'guard.vmdl').read_text(encoding='utf-8')
        slots = {m['name'].lower()+'.vmat' for m in mesh['materials']}
        pairs = re.findall(r'from = "([^"]+)" to = "([^"]+)"',doc)
        self.assertEqual({s for s,_ in pairs}, slots)
        files = re.findall(r'filename = "([^"]+\.fbx)"',doc)
        self.assertEqual({Path(p).stem for p in files}, {'guard','stand','walk','scan'})
        for path in files:
            data = (assets/path).read_bytes()
            self.assertTrue(data.startswith(b'Kaydara FBX Binary'))
            self.assertNotIn(b'/home/', data)
        for slot, path in pairs:
            self.assertEqual(Path(path).name,slot)
            material = (assets/path).read_text(encoding='utf-8')
            for tex in re.findall(r'Texture\w+ "([^"]+)"',material):
                if tex.startswith('materials/'):
                    self.assertIn(tex, ['materials/default/default_normal.tga', 'materials/dev/primary_white_color.tga'])
                else:
                    self.assertTrue((assets/tex).read_bytes().startswith(b'\x89PNG\r\n\x1a\n'),tex)


if __name__ == '__main__':
    unittest.main()

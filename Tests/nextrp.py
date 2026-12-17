import copy
import importlib.util
import json
from pathlib import Path
import sys
import tempfile
import unittest
from zipfile import ZipFile

spec = importlib.util.spec_from_file_location('nextrp', Path(__file__).parents[1] / 'import_nextrp.py')
nrp = importlib.util.module_from_spec(spec)
spec.loader.exec_module(nrp)
players = [dict(id=4, steam_id='STEAM_0:1:10', char_slots=2, discord_id='discard')]
chars = [
    dict(character_id=20, player_id=4, rpid='03-0021', team_id='1st', rank='LT',
         character_nickname='Сова', flag='{"MED":true,"JET":true}', money=550, exp=240,
         model='discard', inventory='discard'),
    dict(character_id=27, player_id=4, rpid='03-0022', team_id='shadow', rank='CPL',
         character_nickname='Штиль', flag='[]', money=40, exp=60)
]


class Migration(unittest.TestCase):
    def test_valid(self):
        save = nrp.convert(players, chars)
        self.assertEqual(len(save['People']), 1)
        self.assertNotIn('discard', json.dumps(save))
        self.assertEqual(save['Officers'], [])
        self.assertEqual(save['Next'], 28)
        account = str(76561197960265728+21)
        self.assertEqual(save['People'][account]['PriorRank'], 6)
        self.assertEqual(save['People'][account]['Patches'], 34)
        self.assertEqual(save['Reserves'][account][0]['Balance'], 40)
        self.assertEqual(save['Reserves'][account][0]['Job'], 3)
        self.assertEqual(save['Slots'][account], 2)

    def test_reject(self):
        for k, v in [('rpid', '3-21'), ('team_id', 'admin'), ('character_id', 20),
                     ('character_id', -1), ('player_id', 9), ('flag', {'JET': True}),
                     ('flag', {'CMD': 'false'}), ('rank', 'INVALID'), ('money', -5),
                     ('character_nickname', '<x>')]:
            with self.subTest(field=k):
                rows = copy.deepcopy(chars)
                rows[-1][k] = v
                with self.assertRaises(ValueError):
                    nrp.convert(players, rows)
        with self.assertRaises(ValueError):
            nrp.convert([dict(players[0], char_slots=1)], chars)
        with self.assertRaises(ValueError):
            nrp.convert([dict(players[0], steam_id='0')], chars)
        with self.assertRaises(ValueError):
            nrp.convert(players, [])

    def test_packages(self):
        with tempfile.TemporaryDirectory() as d:
            mode, assets, native = [Path(d) / n for n in ('mode.zip', 'assets.zip', 'native.zip')]
            with ZipFile(mode, 'w') as z:
                z.writestr(nrp.ROOT+'config/sh_jobs.lua',
                           "TEAM_C = NextRP.createJob('Test', {\nid='cadet',\nranks={\n['RCT']={\n}\n},\nflags={}\n})")
                z.writestr(nrp.ROOT+'config/sv_mysql.lua', 'discard')
                z.writestr(nrp.ROOT+'modules/chars/sv.lua', 'error()')
            with ZipFile(assets, 'w') as z:
                z.writestr('addons/test/c.lua', 'error()')
            with ZipFile(native, 'w') as z:
                z.writestr('bin/unused.dll', b'discard')
            audit = nrp.inventory(mode, assets, native)
            self.assertNotIn('discard', json.dumps(audit))
            self.assertEqual(audit['mode']['rank_count'], 1)
            self.assertEqual(audit['addons']['packages'], 1)
            self.assertEqual(audit['bin']['native'], 1)
            with ZipFile(native, 'a') as z:
                z.writestr('../bad', 'bad')
            with self.assertRaises(ValueError):
                nrp.inventory(mode, assets, native)


if __name__ == '__main__':
    if len(sys.argv) == 3 and sys.argv[1] == '--fixture':
        Path(sys.argv[2]).write_text(json.dumps(nrp.convert(players, chars)), encoding='utf-8')
    else:
        unittest.main()

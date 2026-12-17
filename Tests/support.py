import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

spec = importlib.util.spec_from_file_location('support', Path(__file__).parents[1] / 'Server/support.py')
support = importlib.util.module_from_spec(spec)
spec.loader.exec_module(support)
one, two = str(support.BASE + 1), str(support.BASE + 2)


class Grants(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.file = self.root / "supporters.json"

    def test_roundtrip(self):
        self.assertEqual(support.update(self.root, "status", one), [])
        self.assertFalse(self.file.exists())
        for _ in range(2):
            self.assertEqual(support.update(self.root, "grant", one, "helios"), ["helios"])
            support.update(self.root, "grant", two, "pulsar")
        self.assertEqual(support.update(self.root, "grant", one, "aurora"), ["helios", "aurora"])
        self.assertEqual(support.update(self.root, "revoke", one, "helios"), ["aurora"])
        self.assertEqual(support.update(self.root, "status", two), ["pulsar"])
        self.assertEqual(support.update(self.root, "revoke", one, "aurora"), [])
        self.assertEqual(support.update(self.root, "revoke", one, "aurora"), [])
        self.assertEqual(json.loads(self.file.read_text()), {two: ["pulsar"]})
        self.assertEqual(list(self.root.iterdir()), [self.file])

    def test_invalid(self):
        for account, sku in [(str(support.BASE), "aurora"), (str(support.BASE+2**32), "helios"),
                             ("session-1", "helios"), (one, "CMD"), (one, None)]:
            with self.assertRaises(ValueError):
                support.update(self.root, "grant", account, sku)
        self.assertFalse(self.file.exists())

    def test_no_corrupt_overwrite(self):
        for text in ["{", "[]", "null", '{"invalid":[]}', '{"'+one+'":["helios"],"'+one+'":["aurora"]}',
                     json.dumps({one: ["jet"]}), json.dumps({one: ["helios"]*2})]:
            self.file.write_text(text)
            with self.assertRaises(ValueError):
                support.update(self.root, "grant", two, "pulsar")
            self.assertEqual(self.file.read_text(), text)

    def test_lock(self):
        (self.root / ".supporters-lock").mkdir()
        with self.assertRaises(FileExistsError):
            support.update(self.root, "grant", one, "helios")
        self.assertFalse(self.file.exists())


if __name__ == "__main__":
    unittest.main()

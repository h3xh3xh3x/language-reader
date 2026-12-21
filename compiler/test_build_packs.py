import hashlib
import json
import pathlib
import tempfile
import unittest
import zipfile

from build_packs import build_pack

COMPILER = pathlib.Path(__file__).parent


class PackTests(unittest.TestCase):
    def test_samples_compile_reproducibly(self):
        with tempfile.TemporaryDirectory() as directory:
            first = pathlib.Path(directory) / "first.readpack"
            second = pathlib.Path(directory) / "second.readpack"
            for language in ("uk", "la"):
                with self.subTest(language=language):
                    source = COMPILER / "samples" / f"{language}.json"
                    build_pack(source, first)
                    build_pack(source, second)
                    self.assertEqual(first.read_bytes(), second.read_bytes())
                    with zipfile.ZipFile(first) as pack:
                        manifest = json.loads(pack.read("manifest.json"))
                        self.assertEqual(manifest["schemaVersion"], "1.0")
                        self.assertEqual(manifest["language"], language)
                        self.assertEqual(
                            set(pack.namelist()), {"manifest.json", *manifest["files"]}
                        )
                        for name, sha256 in manifest["files"].items():
                            self.assertEqual(hashlib.sha256(pack.read(name)).hexdigest(), sha256)
                        base = json.loads(pack.read("variants/base/01.json"))
                        contrast = json.loads(pack.read("variants/past/01.json"))
                        alignment = json.loads(pack.read("alignments.json"))[0]
                        self.assertIn(alignment["base"], [sentence["id"] for sentence in base])
                        self.assertEqual(alignment["past"], contrast[0]["id"])
                        self.assertIn(len(base), range(3, 6))
                        item = json.loads(pack.read("practice/01.json"))[0]
                        self.assertNotIn(item["scene"], {sentence["scene"] for sentence in base})
                        token = base[0]["tokens"][0]
                        start, end = token["range"]
                        self.assertEqual(base[0]["text"][start:end], {"uk": "Олена", "la": "Iulia"}[language])

    def test_dangling_head_is_rejected_before_writing(self):
        with tempfile.TemporaryDirectory() as directory:
            source = COMPILER.parent / "contracts" / "fixtures" / "dangling-head.json"
            out = pathlib.Path(directory) / "invalid.readpack"
            with self.assertRaisesRegex(ValueError, "dangling head"):
                build_pack(source, out)
            self.assertFalse(out.exists())


if __name__ == "__main__":
    unittest.main()

import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unicodedata
import unittest
import zipfile

from generate_stress_pack import generate


class StressPackTests(unittest.TestCase):
    def test_reproducible_archive_with_5000_marked_occurrences(self):
        with TemporaryDirectory() as temporary:
            first = Path(temporary) / "first.readpack"
            second = first.with_name("second.readpack")
            generate(first)
            generate(second)
            self.assertEqual(first.read_bytes(), second.read_bytes())
            with zipfile.ZipFile(first) as archive:
                manifest = json.loads(archive.read("manifest.json"))
                self.assertEqual(manifest["workId"], "acceptance-stress-uk-5000")
                for entry, digest in manifest["files"].items():
                    self.assertEqual(hashlib.sha256(archive.read(entry)).hexdigest(), digest)
                base = json.loads(archive.read("variants/base/01.json"))

        self.assertEqual(len(base), 5)
        self.assertEqual(sum(len(sentence["tokens"]) for sentence in base), 5000)
        for sentence in base:
            text = sentence["text"]
            self.assertEqual(unicodedata.normalize("NFC", text), text)
            self.assertEqual(text.count("📚"), 250)
            self.assertEqual(text.count(" — "), 249)
            self.assertEqual(text.count("«"), 250)
            self.assertEqual(text.count("»"), 250)
            words = [text[start:end] for start, end in (token["range"] for token in sentence["tokens"])]
            self.assertEqual(words, ["Оле́на", "чита́є", "кни́жку", "вго́лос"] * 250)
            self.assertEqual(len({token["id"] for token in sentence["tokens"]}), 1000)

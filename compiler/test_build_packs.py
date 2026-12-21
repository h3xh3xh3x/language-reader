import hashlib
import json
import pathlib
import tempfile
import unittest
import wave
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
                        self.assertNotIn("media/base.wav", manifest["files"])
                        self.assertNotIn("cues/base.json", manifest["files"])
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
                        self.assertTrue(item["hints"])
                        self.assertTrue(item["distractors"])
                        self.assertNotIn(item["scene"], {sentence["scene"] for sentence in base})
                        token = base[0]["tokens"][0]
                        start, end = token["range"]
                        self.assertEqual(base[0]["text"][start:end], {"uk": "Олена", "la": "Iulia"}[language])

    def test_frozen_narration_is_reproducible_and_bound_to_spoken_text(self):
        with tempfile.TemporaryDirectory() as directory:
            root = pathlib.Path(directory)
            original = root / "original.readpack"
            modified = root / "modified.readpack"
            changed_source = root / "changed.json"
            for language in ("uk", "la"):
                with self.subTest(language=language):
                    source = COMPILER / "samples" / f"{language}.json"
                    narration = COMPILER.parent / "narration" / language
                    build_pack(source, original, narration)
                    build_pack(source, modified, narration)
                    self.assertEqual(original.read_bytes(), modified.read_bytes())

                    story = json.loads(source.read_text(encoding="utf-8"))
                    next(iter(story["lexicon"].values()))["gloss"] = "Edited gloss"
                    changed_source.write_text(json.dumps(story), encoding="utf-8")
                    build_pack(changed_source, modified, narration)
                    with zipfile.ZipFile(original) as first, zipfile.ZipFile(modified) as second:
                        first_files = json.loads(first.read("manifest.json"))["files"]
                        second_files = json.loads(second.read("manifest.json"))["files"]
                        self.assertNotEqual(first_files["lexicon.json"], second_files["lexicon.json"])
                        rights = json.loads(first.read("rights.json"))
                        self.assertEqual(rights["approval"], "development-only")
                        self.assertEqual(set(rights["resources"]), set(first_files) - {"rights.json"})
                        self.assertEqual(first.read("media/base.wav"), (narration / "base.wav").read_bytes())
                        for resource in ("media/base.wav", "cues/base.json"):
                            self.assertEqual(first_files[resource], hashlib.sha256(first.read(resource)).hexdigest())
                            self.assertEqual(first_files[resource], second_files[resource])

                    story["base"][0]["text"] += "!"
                    changed_source.write_text(json.dumps(story), encoding="utf-8")
                    previous = modified.read_bytes()
                    with self.assertRaisesRegex(ValueError, "stale narration text"):
                        build_pack(changed_source, modified, narration)
                    self.assertEqual(modified.read_bytes(), previous)

    def test_narration_rejects_pcm_below_reader_sample_rate(self):
        source = COMPILER / "samples" / "uk.json"
        original = COMPILER.parent / "narration" / "uk" / "base.json"
        metadata = original.read_text(encoding="utf-8")
        with tempfile.TemporaryDirectory() as directory:
            root = pathlib.Path(directory)
            (root / "base.json").write_text(metadata, encoding="utf-8")
            with wave.open(str(root / "base.wav"), "wb") as wav:
                wav.setnchannels(1)
                wav.setsampwidth(2)
                wav.setframerate(4000)
                wav.writeframes(b"\x01\x00" * (4 * json.loads(metadata)["durationMs"]))
            destination = root / "invalid.readpack"
            with self.assertRaisesRegex(ValueError, "canonical.*PCM"):
                build_pack(source, destination, root)
            self.assertFalse(destination.exists())

    def test_invalid_metadata_annotations_and_practice(self):
        sample = COMPILER / "samples" / "uk.json"
        cases = {
            "zero revision": lambda story: story.update(revision=0),
            "boolean revision": lambda story: story.update(revision=True),
            "missing token explanation": lambda story: story["base"][0]["tokens"][0].pop("why"),
            "fractional offset": lambda story: story["base"][0]["tokens"][0]["range"].__setitem__(0, 2.5),
            "null alignment": lambda story: story["alignments"][0].update(
                base="absent", past="absent", scene=None
            ),
            "empty provenance": lambda story: story["rights"].update(provenance=""),
            "null rights": lambda story: story.update(rights=None),
            "missing approval": lambda story: story["rights"].pop("approval"),
            "incomplete rights": lambda story: story["rights"]["resources"].pop(),
            "empty answers": lambda story: story["practice"][0].update(accepted=[]),
            "non-array hints": lambda story: story["practice"][0].update(hints="Hint"),
            "blank hint": lambda story: story["practice"][0].update(hints=[" "]),
            "missing distractor explanation": lambda story: story["practice"][0].update(distractors=[{"answer": "other"}]),
            "empty explanation": lambda story: story["practice"][0].update(explanation=" "),
            "empty paradigm": lambda story: next(iter(story["lexicon"].values())).update(paradigm=" "),
            "seen contrast scene": lambda story: (
                story["past"].append({"id": "contrast-only", "scene": "new-recipient",
                                      "text": "Contrast only.", "tokens": []})
            ),
        }
        with tempfile.TemporaryDirectory() as directory:
            source = pathlib.Path(directory) / "invalid.json"
            destination = pathlib.Path(directory) / "invalid.readpack"
            for name, mutate in cases.items():
                with self.subTest(name=name):
                    story = json.loads(sample.read_text(encoding="utf-8"))
                    mutate(story)
                    source.write_text(json.dumps(story), encoding="utf-8")
                    with self.assertRaises(ValueError):
                        build_pack(source, destination)
                    self.assertFalse(destination.exists())

    def test_dangling_head_is_rejected_before_writing(self):
        with tempfile.TemporaryDirectory() as directory:
            source = COMPILER.parent / "contracts" / "fixtures" / "dangling-head.json"
            out = pathlib.Path(directory) / "invalid.readpack"
            with self.assertRaisesRegex(ValueError, "dangling head"):
                build_pack(source, out)
            self.assertFalse(out.exists())


if __name__ == "__main__":
    unittest.main()

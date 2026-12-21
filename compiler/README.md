# Build the sample books

From the repository root with CPython 3.14.7:

```powershell
python -m unittest discover -s compiler
python compiler/build_packs.py compiler/samples/uk.json out/uk.readpack
python compiler/build_packs.py compiler/samples/la.json out/la.readpack
```

The compiler uses only the standard library and local inputs. It writes uncompressed ZIP entries in path order with fixed metadata. JSON uses UTF-8, sorted keys and LF line endings. Both stories are silent development samples.

[Readpack 1.0](../contracts/readpack-v1.schema.json) defines the manifest and the content records. The two sample sources are valid fixtures. The [dangling-head fixture](../contracts/fixtures/dangling-head.json) is a minimal source fragment with a nonexistent sentence-local head ID. The compiler rejects the fragment before creating the destination.

Each manifest records lowercase SHA-256 hashes over the exact bytes of the other entries. Each variant file contains an ordered array of sentences. Token ranges are half-open Unicode scalar offsets into NFC sentence text. Alignments connect sentence IDs in both variants through a shared scene. The lexicon maps sense IDs to lemma and gloss. Practice items include an unseen scene, prompt, accepted answers and explanation. The rights record describes provenance and the development-only approval applying to each listed resource.

| ZIP entry | Schema location |
| --- | --- |
| manifest.json | Root |
| rights.json | `#/$defs/rights` |
| variants/base/01.json, variants/past/01.json | `#/$defs/passage` |
| alignments.json | `#/$defs/alignments` |
| lexicon.json | `#/$defs/lexicon` |
| practice/01.json | `#/$defs/practice` |

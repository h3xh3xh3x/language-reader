# Build the sample books

From the repository root with CPython 3.14.7:

```powershell
python -m unittest discover -s compiler
python compiler/build_packs.py compiler/samples/uk.json out/uk.readpack
python compiler/build_packs.py compiler/samples/la.json out/la.readpack
```

The compiler uses only the standard library and local inputs. It writes uncompressed ZIP entries in path order with fixed metadata. JSON uses UTF-8, sorted keys and LF line endings. Both development samples build as silent packs by default.

To include the frozen synthetic base-variant narration, pass its folder during compilation.

```powershell
python compiler/build_packs.py compiler/samples/uk.json out/uk-narrated.readpack --narration narration/uk
python compiler/build_packs.py compiler/samples/la.json out/la-narrated.readpack --narration narration/la
```

The folder supplies `base.wav` and `base.json`. The compiler checks the 16-bit mono PCM duration and ordered, non-overlapping sentence cues. Each cue uses track-local integer milliseconds with an inclusive start and exclusive end. Its lowercase SHA-256 identifies the exact UTF-8 sentence text, including punctuation and decorative characters. Changes to spoken text require regenerated narration. Changes to glosses and paradigms preserve the narration hashes. The narrated pack records synthetic provenance and development-only approval. Pronunciation review remains pending.

[Readpack 1.0](../contracts/readpack-v1.schema.json) defines the manifest and the content records. The two sample sources are valid fixtures. The [dangling-head fixture](../contracts/fixtures/dangling-head.json) is a minimal source fragment with a nonexistent sentence-local head ID. The compiler rejects the fragment before creating the destination.

Each manifest records lowercase SHA-256 hashes over the exact bytes of the other entries. Each variant file contains an ordered array of sentences. Token ranges are half-open Unicode scalar offsets into NFC sentence text. Alignments connect sentence IDs in both variants through a shared scene. The lexicon maps sense IDs to a lemma, gloss and optional paradigm note. Practice items include an unseen scene, prompt, accepted answers and explanation. The rights record describes provenance and the development-only approval applying to each listed resource.

| ZIP entry | Schema location |
| --- | --- |
| manifest.json | Root |
| rights.json | `#/$defs/rights` |
| variants/base/01.json, variants/past/01.json | `#/$defs/passage` |
| alignments.json | `#/$defs/alignments` |
| lexicon.json | `#/$defs/lexicon` |
| practice/01.json | `#/$defs/practice` |
| cues/base.json | Optional, `#/$defs/narration` |
| media/base.wav | Optional PCM WAV paired with `cues/base.json`. The compiler requires a canonical 44-byte header with mono 16-bit samples at 8–192 kHz, and a file size up to 48 MiB. |

Practice `hints` are an optional ordered array of nonblank strings. Optional `distractors` give alternative answers and targeted feedback, with nonblank `answer` and `explanation` strings on each entry. The `accepted` array still defines correct responses.

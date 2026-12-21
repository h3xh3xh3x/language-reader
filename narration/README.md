# Sample narration

These Ukrainian and Latin tracks use the bundled `uk` and `la` voices from eSpeak NG via `espeakng-loader` 0.2.4. The generator reads the original course sample stories in `compiler/samples`, omits the decorative book emoji from speech, and hashes the exact written text for each cue. It synthesizes each base sentence independently and concatenates the resulting mono 16-bit PCM. Cue boundaries are derived from the resulting frame counts and rounded down to integer milliseconds.

The tracks are synthetic, development-only demonstration assets. Pronunciation review by Ukrainian and Latin reviewers remains pending.

Run the following from the repository root in a Python environment with `espeakng-loader` installed. Synthesis runs locally after the dependency is installed. The committed tracks were generated on Windows x64.

```text
python -m pip install espeakng-loader==0.2.4
python narration/generate.py
```

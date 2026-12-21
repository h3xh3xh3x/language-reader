# Reader acceptance fixtures

From the repository root, generate the stress pack and the narrated companion packs.

```powershell
$packDir = Join-Path ([System.IO.Path]::GetTempPath()) 'language-reader-acceptance'
python -B tools/acceptance/generate_stress_pack.py "$packDir/stress-uk.readpack"
python -B compiler/build_packs.py compiler/samples/uk.json "$packDir/uk.readpack" --narration narration/uk
python -B compiler/build_packs.py compiler/samples/la.json "$packDir/la.readpack" --narration narration/la
python -B -m unittest discover -s tools/acceptance -v
```

The stress pack has 5,000 annotated word occurrences in the base passage. The compiler currently accepts three to five base sentence records, so the fixture uses five records of 1,000 words each. This exercises large native text ranges and wrapping. A chapter with thousands of ordinary sentences remains outside this fixture's coverage. The separate contrast and practice item support the compiler's required structure. The fixture has no audio. Use the companion packs for playback and cue drift.

## Windows M1-08

- Record reader commit, Windows version, hardware, display resolution and refresh rate, and reader build configuration. Import all three packs and disconnect before exercising offline reading.
- Open the stress pack at 100% and 200% reader font scale. Repeat in a narrow window. Tap or click near the start, middle and end, including a word next to 📚 and one split from its neighbors by a line wrap. Inspect separate occurrences of «Оле́на» and check that each selects its own range, including the full combining accent.
- Drag-select and copy across «», a dash, a non-BMP emoji and a visual line wrap. Paste into a plain-text editor and compare the selected characters, including spaces and accents. Scroll across sentence boundaries and inspect again.
- Navigate and inspect with the keyboard and Narrator, including opening and closing the inspector and reaching explanations. Enter Ukrainian in a practice field with the intended input method and confirm reader shortcuts do not trigger during editing or composition.
- Warm the pack and inspector with an initial lookup. Measure at least 20 cached pointer-to-inspector timings across the passage at each scale. Use event and rendered-frame timestamps or a high-frame-rate recording that captures input and the rendered response. Measure pointer activation to the first frame with the correct inspector result. Record method, resolution, sample count, median, 95th percentile, maximum and samples at or above the proposed 100 ms target.
- With a narrated companion pack, measure actual audible cue onset against the first frame with the corresponding sentence highlight. Use a synchronized audio/video capture and the supplied cue offsets. Record the track, playback speed, method, cue count and signed and absolute errors. Compare the largest absolute error with the proposed 150 ms target. Repeat after seeking and changing speed. Verify word inspection leaves playback position alone and restarting the reader restores the saved position.

## Android M1-09

- From a clean checkout, record the reader commit, .NET SDK and workloads (`dotnet --info` and `dotnet workload list`), Android SDK/API, device or emulator model and OS, and the exact restore, build and deployment commands used for the reader app. Record build and device results separately.
- Copy the same three archives to the device or emulator and import them. Disconnect and open the stress pack. Tap repeated occurrences around a wrap and near the end. Verify the correct word in the bottom sheet, then dismiss it. Long-press, select and copy across accents, emoji and punctuation.
- Rotate with the bottom sheet open, then background and resume. Check the restored reading location, selection and usable controls. Repeat after increasing system text size. With a narrated companion, check resume position and word taps during playback. Record device observations or the blocker for each untested step.

## Verification recorded

Python 3.14.7 passed the fixture test above, which recompiles the archive twice and checks byte reproducibility, package hashes, text, ranges and occurrence counts. Windows and Android device runs and timing results are pending.

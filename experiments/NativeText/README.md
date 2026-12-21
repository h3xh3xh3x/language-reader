# Native flowing text experiment

M1-02 tests a two-sentence Ukrainian sample with repeated words and combining stress marks. The Windows head lays out WinUI rich text in a selectable paragraph. A tap resolves the native text position to its run, and the simulated clock underlines the active sentence without replacing the paragraph. The Android head uses selectable TextView text, native touch offsets and an underline span. The inspector shows the exact word occurrence and its UTF-16 position. The simulated clock is silent.

From this directory, use .NET SDK 11.0.100-rc.3.26522.148, MAUI 11.0.0-rc.2.26505.5 and the matching installed Windows and Android workload manifests. This run used Android workload 37.2.0-rc.2.84.

```powershell
dotnet run --project Checks
dotnet build App -f net11.0-windows10.0.19041.0 -p:NuGetAudit=false
dotnet build App -f net11.0-android -p:NuGetAudit=false
```

The portable check executable needs only the .NET SDK. All eight checks passed, and both platform heads built with zero warnings or errors. It covers lossless text assembly, repeated occurrences, combining marks, punctuation, clock independence and cue boundaries.

## Manual checks pending

- Windows launch: run the unpackaged NativeText.exe from the Windows build directory. Use the installed Windows App SDK runtime.
- Click each occurrence of Оле́на, including one after line wrapping. Check distinct inspector positions while the simulated clock plays.
- Drag-select and copy across the comma and line breaks. Paste into a plain text editor and check whitespace, punctuation and combining marks. Confirm the inspector does not change on drag and that cue updates preserve the selection.
- Resize to a narrow window and move the text size slider between 20 and 40. Check the keyboard inspection button, focus order, Narrator and high contrast.
- Deploy the Android APK to an emulator or device. Repeat tap, long-press selection and copy checks, including during cue updates. Check rotation and background/resume.
- A 5,000-word stress run, pointer-to-inspector latency, and drift against actual audio remain open. This sample exercises neither long-chapter virtualization nor audio playback.

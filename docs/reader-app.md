# Native reader

Reader.App uses WinUI and Android native text and media controls. The pinned SDK is .NET 11.0.100-rc.3.26522.148, with MAUI 11.0.0-rc.2.26505.5 and Android workload 37.2.0-rc.2.84. Configure the .NET CLI, Windows App SDK runtime, Android SDK and JDK before building.

From the repository root, compile the bundled sample packs before building either head. Python only runs on the development machine.

```powershell
python compiler/build_packs.py compiler/samples/uk.json out/uk-narrated.readpack --narration narration/uk
python compiler/build_packs.py compiler/samples/la.json out/la-narrated.readpack --narration narration/la

dotnet run --project tests/Reader.Session.Checks
Push-Location src/Reader.App
dotnet build -f net11.0-windows10.0.19041.0
dotnet build -f net11.0-android
Pop-Location
```

The portable session checks build, install and read both narrated archives, including their WAVs and cue tables. The executable can also run directly from its build directory. Failures print to stderr and return exit code 1.

Both native heads built with zero warnings and errors, and the portable narrated checks passed for both languages. The MAUI builds used `-p:NuGetAudit=false` with the local package cache. Android requires API 24 or later.

## Reading and listening

Open one of the two bundled books, or use **Import book** to install a local package. The picker accepts a local file and the immutable store validates it before opening. Samples are available offline. The player shows each track’s voice label and unavailable versions have disabled narration controls.

Choose a scene to navigate and seek. Tap a word or activate **Inspect next word** to read its gloss, morphological features, governing word, explanation and available paradigm. Native selection lets you copy text. **Replay sentence** starts at the reading sentence’s cue. **Follow audio** resumes movement with spoken sentences after manual scrolling.

**Compare** shows the aligned sentence, or the whole corresponding scene when only the scene matches. **Read past version** and **Read original** pause audio and navigate by alignment. Only the original currently carries a track. Returning to it seeks to the aligned cue rather than reusing an offset. A scene without a corresponding passage displays that state and disables version switching.

Pause and resume, backgrounding, and reopening a book in the same app window preserve the in-memory session. The session also exposes a snapshot for the profile integration. Restart persistence and the imported-edition library remain part of that later integration.

## Manual acceptance

- Windows. Launch the unpackaged Reader.App.exe from the Windows output directory. On Android, install the built APK on a device or emulator and open Language Reader. The following checks apply to both.
- Open both bundled packs, then import an actual pack in a fresh app-data environment. Switch offline and verify that the visible voice labels say synthetic and both recordings are audible.
- Play, pause, drag the timeline, replay and change speed while playing. Check that the sentence underline follows the correct voice and that cue transitions match the current clock. Rapidly seek and switch books near the end of a track. Confirm that the previous recording or highlight never resumes.
- Select a word while playing and verify that the gloss changes and playback continues. Copy a phrase with punctuation and verify the text at different sizes. Click the emoji-adjacent Ukrainian word and check the expected surface. Check the control focus order and screen reader announcements.
- Select the first scene, compare versions, switch to the past variant, and then switch back. Confirm the voice pauses and the base position returns to the aligned event. Check that the second scene displays the missing-comparison state.
- Turn off follow, choose a scene, and verify the page stays put when playback advances. Re-enable follow and check that it moves with the active cue. Reopen the book in the same window and confirm that the selection, follow state and audio position are restored independently.
- On Android, test touch selection, rotation and background/resume on the same installation. Check actual audio and cue drift on a device. Windows and Android interaction and timing checks require manual acceptance.

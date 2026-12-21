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

The app opens the latest book on restart. **Library** reopens any edition the profile has previously visited, including imported editions. The private SQLite profile saves the book, variant, sentence, audio position, reading size, playback speed and follow setting. A revised edition keeps a stable or remapped sentence and starts with a fresh audio offset. Inspected words are restored when reopening a book in the same window.

If a revision has no match for a saved sentence, the app opens a starting passage and keeps the previous bookmark until you explicitly choose a new reading position.

## Practice

Select **Practice** to pause the narration and open an unseen transfer item when one is available. Use the same prompt in choose or type mode and reveal authored hints one at a time. Feedback explains the submitted form. Returning to reading keeps the same sentence and paused audio position.

Practice items without a distinct distractor use typed mode. Verbatim and ambiguity policies are available in the portable practice API. Installed readpack 1.0 items supply accepted forms, distractors and hints.

Practice records the authored option for choice submissions. Typed answers stay in memory only for grading. Recognition and production use their own schedules. A failed write offers a retry using the original event ID.

For automated Windows acceptance, launch the Debug build with `LANGUAGE_READER_SMOKE=1` in the launch environment. The app uses the fixed `smoke` child of its private data directory for both books and the profile. Keep the variable unset for ordinary reading. Release builds always use the standard private directory.

## Manual acceptance

- Windows. Launch the unpackaged Reader.App.exe from the Windows output directory. On Android, install the built APK on a device or emulator and open Language Reader. The following checks apply to both.
- Open both bundled packs, then import an actual pack in a fresh app-data environment. Switch offline and verify that the visible voice labels say synthetic and both recordings are audible.
- Play, pause, drag the timeline, replay and change speed while playing. Check that the sentence underline follows the correct voice and that cue transitions match the current clock. Rapidly seek and switch books near the end of a track. Confirm that the previous recording or highlight never resumes.
- Select a word while playing and verify that the gloss changes and playback continues. Copy a phrase with punctuation and verify the text at different sizes. Click the emoji-adjacent Ukrainian word and check the expected surface. Check the control focus order and screen reader announcements.
- Select the first scene, compare versions, switch to the past variant, and then switch back. Confirm the voice pauses and the base position returns to the aligned event. Check that the second scene displays the missing-comparison state.
- Turn off follow, choose a scene, and verify the page stays put when playback advances. Re-enable follow and check that it moves with the active cue. Reopen the book in the same window and confirm that the selection, follow state and audio position are restored independently.
- Start practice during playback and confirm the audio pauses. Reveal a hint, submit an authored distractor, switch to typed mode and submit an accepted answer. Confirm the feedback carries the same prompt and that returning to reading preserves the paused position.
- Import a different edition, switch to a bundled sample, and reopen the imported edition through Library. Change the text size to 52, turn follow off, seek to a memorable position and close the window. Relaunch and confirm the edition, settings, sentence and audio position are restored.
- On Android, test touch selection, rotation and background/resume on the same installation. Check actual audio and cue drift on a device. Windows and Android interaction and timing checks require manual acceptance.

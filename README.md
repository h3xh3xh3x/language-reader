# Language Reader

A native reader for annotated, narrated language packs. See [architecture](Reader-Architecture.md), [backlog](BACKLOG.md), [reader app](docs/reader-app.md), and [acceptance fixtures and procedures](tools/acceptance/README.md).

## Build and checks

Configure Python, the pinned .NET SDK and MAUI/Android workloads, Windows App SDK runtime, Android SDK and JDK as described in the reader app guide. From the repository root, generate the bundled packs before either app build:

```powershell
python compiler/build_packs.py compiler/samples/uk.json out/uk-narrated.readpack --narration narration/uk
python compiler/build_packs.py compiler/samples/la.json out/la-narrated.readpack --narration narration/la
python -m unittest discover -s compiler -v
python -m unittest discover -s tools/acceptance -v
dotnet run --project tests/Reader.Packages.Checks
dotnet run --project tests/Reader.Storage.Checks
dotnet run --project tests/Reader.Practice.Checks
dotnet run --project tests/Reader.Session.Checks
dotnet run --project experiments/NativeText/Checks
Push-Location src/Reader.App
dotnet build -f net11.0-windows10.0.19041.0
dotnet build -f net11.0-android
Pop-Location
```

For Android, choose a test device from `adb devices`, then use its serial and the APK produced by the build:

```powershell
$serial = Read-Host "Android test device serial"
adb -s $serial install -r src/Reader.App/bin/Debug/net11.0-android/org.languagereader.app-Signed.apk
adb -s $serial shell monkey -p org.languagereader.app 1
```

## Recorded smoke evidence

On commit `b18c951`, Windows UI Automation on an AMD Ryzen 9 5900X and Windows build 19045 exercised Ukrainian inspection and gloss, comparison, and media-clock advancement to the second sentence. It imported and inspected the 5,000-word stress pack through the picker, switched the Latin variant, paused, sought to 2400 ms and replayed. At 1.25x, the clock advanced from 516 to 2564 ms over 1617 ms while the inspector remained usable.

This does not establish audible cue drift. Actual pronunciation, IME, Narrator and device timing remain pending. No Android AVD or device was tested. Follow the acceptance procedures for those checks.

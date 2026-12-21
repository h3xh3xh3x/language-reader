# Local readpack import

Run the portable checks from the repository root using .NET SDK 11.0.100-rc.3.26522.148 and Python 3.14.7.

```powershell
dotnet run --project tests/Reader.Packages.Checks
```

The checks build both sample packs with the Python compiler, import the resulting archives, and exercise malformed copies with refreshed hashes. The core projects require no MAUI workload or external package.

The built check executable can also run directly from its build directory. It finds the compiler by walking up from the executable and reports failures on stderr with exit code 1.

`ReadpackStore.Install(Stream)` stages a package under its local app-data root and validates it before moving it into the immutable revision directory. The store keys editions by both work ID and edition ID and opens the highest installed revision by default. Sessions can pass an explicit revision to `IBookStore.Open` to pin it. Revisions must increase. The store keeps older archives readable and cleans the staging file when staging or validation fails.

The 1.0 reader accepts the compiler's six required resources, plus the optional resources below. Add each optional file to both manifest hashes and rights resources. The store keeps the ZIP intact and reads entries in memory. It accepts the documented ASCII paths exactly and checks that entries are regular files with unique names. The maximum is 4 MiB per JSON entry, 48 MiB per WAV, 64 MiB of uncompressed content, and 65 MiB per archive. It accepts single-disk ZIP archives with a standard end-of-directory record. Hash verification checks integrity. Publisher authentication is a separate requirement for automatic downloads.

## Bookmark remaps

`remaps.json` maps a removed sentence ID from the preceding revision to an existing sentence ID in the new revision. Keep IDs for unchanged sentences. Use explicit remaps when a correction changes the ID.

```json
{ "uk.s1-old": "uk.s1" }
```

The store always checks remap targets and checks source IDs when the preceding revision is installed. Fresh installs and upgrades across a revision gap can carry remaps from an unseen predecessor. The store walks installed revisions in order to resolve bookmarks. If a sentence disappears without a valid remap, the bookmark retains its original revision and ID.

## Optional narration

Supply both `media/base.wav` and `cues/base.json` for base-variant narration. Use little-endian PCM WAV with one or two channels and an integer sample rate from 8 to 192 kHz. The duration in milliseconds is the PCM data size times 1000 divided by bytes per second, rounded down. The cue file declares `track` as `media/base.wav`, `variant` as `base`, a nonblank `voice`, an integer `durationMs`, and a `cues` array. Include one cue per base sentence in reading order. Each cue has its `sentence` ID, inclusive `startMs`, exclusive `endMs`, and lowercase `textSha256` of the exact UTF-8 sentence text. Cues can have gaps and must stay within the track duration. The text hash lets imports reject stale cues when spoken text changes.

## Optional practice feedback

Each practice item may include `hints` as an ordered array of nonblank strings and `distractors` as an array of objects with a nonblank `answer` and `explanation`. Omitted arrays are empty, so previously compiled packs still import.

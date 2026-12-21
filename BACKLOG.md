# Language Reader backlog

[Architecture and acceptance tests](Reader-Architecture.md#9-codex-handoff) govern completion. Integrate on [feature/m1-reader](https://github.com/h3xh3xh3x/language-reader/tree/feature/m1-reader). Keep main for owner-approved promotion. Reserve an open row by recording owner and branch before editing. Done requires reviewed integration and independent verification. Record device evidence separately.

## M1 · Offline reader slice

| ID | Status / owner | Deliverable and acceptance |
|---|---|---|
| M1-01 | Done · b87bb80 · [compiler checks](compiler/README.md) | Start with Python tests. Compile original Ukrainian and Latin stories into deterministic packs. Version the minimal schema, rights and fixtures. Include 3–5 sentences, contrast and unseen item per language. |
| M1-02 | Integrated · 8cb0216 · [manual checks pending](experiments/NativeText/README.md) | Standalone native Windows experiment. Select a word independently of the audio clock, highlight cues, preserve flowing text and copy. Try Android build. |
| M1-03 | Done · 427e74c · [checks](docs/readpack-import.md) | Test C# import against actual compiler output. Mutate valid archives and refresh entry hashes to isolate malformed references. Reject escaping paths, links, collisions, oversized entries, corrupt hashes, invalid cues and dangling IDs. Stage updates, retain readable prior revisions and remap bookmarks. |
| M1-04 | Integrated · c4215e7 · runtime checks pending | Connect import and offline reading to MVVM. Inspect contextual gloss, rule and paradigm. Compare aligned events, pause and seek by scene. Restore selection and follow state independently. |
| M1-05 | Narration and playback integrated · timing pending | Add labeled narration for both stories and track-specific cues. Verify real play, seek, replay, speed, stale events and resume. Gloss edits preserve recording hashes. |
| M1-06 | Grading and content integrated · UI claimed · agent/m1-06-host | Test choice and typed practice, hints, partial explanations, verbatim alternatives, брату and братові, ambiguous Latin and return to passage. |
| M1-07 | Storage integrated · 18df10d · host wiring · agent/m1-06-host | Persist private SQLite profile, settings, bookmarks, attempts and schedules atomically. Test restart, duplicate event IDs, assisted retries, separate skill modes and transfer to a new scene. |
| M1-08 | [Fixture ready](tools/acceptance/README.md) · runtime pending | Windows acceptance on named hardware with 5,000 words, 100% and 200% scale, combining marks, keyboard, IME, copy and screen reader. Measure cached lookup under 100 ms and drift under 150 ms as proposed targets. |
| M1-09 | Android device unavailable · shared verification · Terra Light · agent/m1-09-smoke | Android smoke test with same packs on device or emulator. Check touch, bottom sheet, rotation, background and resume. Record toolchain and reproducible clean build instructions. |

M1-01 and M1-02 passed 3 Python tests and 9 portable C# checks. Windows and Android builds passed. The experiment uses isolated data and a simulated clock. M1-03 now validates compiler output and staged updates. Keep portable tests independent of MAUI. Simulated playback cannot pass narration acceptance.

## Subsequent milestones

| ID | State | Exit criteria |
|---|---|---|
| M2 | Open | Harden native reading and accessible comparison. Record Ukrainian and Latin pronunciation reviews. |
| M3 | Open | Import Luke 15:3–7 from USFM and verified Ukrainian prose from a scan. Preserve verse and page anchors, provenance, corrections and update behavior. Block unresolved rights. |
| M4 | Open | Add reviewed AI-assisted production, cached stages, richer paradigms and controlled variants. Verify frozen rebuilds offline and measure editorial corrections. |
| M5 | Open | Expand goal paths and authorized listening. Evaluate independent comprehension on unseen material. |
| M6 | Open | Verify Android release and iOS host on Mac. Evaluate export and optional sync after migration tests. |

Accounts, catalogue, subscriptions, OCR, live generation and unrestricted translation grading are outside M1.

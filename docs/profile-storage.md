# Local learner profile

Create `SqliteProfileStore` with an absolute database path inside the host app's private data directory. Keep this path separate from the installed readpacks. A store instance represents one local profile. The adapter initializes schema version 1 in a transaction and rejects unfamiliar schema versions.

`IProfileStore` provides global text scale, playback speed and follow settings. It stores a position per work and edition and atomically updates which edition opened last. Each position contains a stable sentence bookmark and the selected variant and audio offset in milliseconds. The reader uses these positions to reopen visited editions from Library. On resume after a revision change, it resolves the bookmark through `IBookStore.ResolveBookmark` and resets the track-local audio offset.

Supply a stable event ID for each submission and reuse that ID if the write must be retried. Save the actual edition, revision, work and scene, and supply the rubric version used to grade. For choice practice, pass the selected authored answer in `SelectedChoice`. The attempt transaction saves grading metadata and the resulting schedule together. Typed responses, explanations and expected answers are omitted. A duplicate event ID returns `false`.

The M1 host submits attempts synchronously in learner interaction order. Scheduling uses the order of committed events and the supplied occurrence time for the next due date. There is no offline submission queue or historical event replay.

Set the skill from the activity's target. Recognition, production, reading and listening each maintain their own schedule. The same scene in another mode or edition counts as prior exposure within the language and work. `ChooseTransfer` returns the first unseen candidate in caller-provided order, or `null` if all candidates have been seen. Apply installed-content and curriculum filters before passing candidates. Misses and assisted successes schedule review for the next day. Ambiguous, disputed and valid-alternative results are retained as exposure. Immediate feedback and spacing retries within a session belong to the host flow.

Run the portable checks with `dotnet run --project tests/Reader.Storage.Checks`. The checks exercise restart, UTC provenance, the review ladder, transfer freshness, language and mode separation, duplicate IDs, concurrent replay and rollback after a forced schedule failure.

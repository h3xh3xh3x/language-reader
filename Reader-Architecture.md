# A native reader for Ukrainian and Latin

Architecture proposal • 21 December 2026 • Windows first, Android next, iOS thereafter

**Product test.** Can I follow a story, discover why a particular word has that form, and apply the same rule to an unfamiliar sentence tomorrow? Each learning path ends in a real reading or listening task chosen by the learner. The reader remains useful after the course is complete.

## 1. Decisions and boundaries

Use C# and native .NET MAUI 11 XAML with MVVM. Target Windows first using WinUI through MAUI. Plan an early Android smoke test and a later iOS build on a Mac. Share the library, navigation state, exercise views and presentation logic. Give continuous text and media playback their own platform adapters. Use no HTML renderer, embedded browser or local HTTP server. Keep the compiler a separate Python CLI with its own dependencies, tests and release cycle.

[Microsoft platform overview](https://learn.microsoft.com/en-us/dotnet/maui/what-is-maui) · [Native handlers](https://learn.microsoft.com/dotnet/maui/user-interface/handlers/) · [Support dates](https://dotnet.microsoft.com/en-us/platform/support/policy/maui)

This recommendation assumes a new project. MAUI 11 has a longer remaining support window than MAUI 10. Record and pin the supported SDK and workload actually tested. A WPF shell would be familiar but would require a separate mobile UI. The largest risk in MAUI is rich text interaction. Test it before building the library UI. If the desktop host proves inadequate, keep the application layer and use a dedicated WinUI host. Avoid two shells until there is evidence for that cost.

```text
Author workstation                              Learner device
source snapshots + rights records               Windows | Android | iOS
        ↓                                               ↓
Python compiler → review → release              Native views + media
                              ↓                         ↕
                    versioned book file → importer → C# sessions
                                                    ↙       ↘
                                       immutable books     profile.db
```

The book contract is the only integration point. A file picker suffices for delivery. Reading, playback, explanations, exercises, scheduling and progress all work offline without an account. The compiler has no learner database. The reader ships without Python, provider keys, parser models or AI dependencies. A future catalogue can distribute the same files.

## 2. What the reader feels like

**First launch.** Choose a language and destination, optionally pick a specific work, then start a short narrated sample. Offer a direct route into the unadapted text. Let the learner choose English glosses, visible stress or macrons and assistance level. Keep settings per language. A learner may follow several paths concurrently.

**Home.** Put Resume first, then a short review queue and the next passage for the chosen goal. Library filters cover language, work, edition, difficulty, register, audio and grammar focus. Show the difference between a retelling, modernized text, teaching example and source edition everywhere a learner changes versions.

```text
Library  /  Ukrainian  /  The parcel           Original story  ▾
──────────────────────────────────────────────────────────────────
Chapters      2   At the door                  Word  Sentence  Rule
  Arrival                                      сестрі   •  сестра
› Delivery    Олена дає сестрі книжку.         to her sister
  Reply       Сестра відкриває книжку.         Dative singular
                                               Who receives it?
              Show English   Compare           дає → сестрі
                                               See all forms
──────────────────────────────────────────────────────────────────
Previous   Play   Replay sentence   Next     0.9×    Practice
```

**Read.** Default to a quiet page with a collapsible outline and inspector. Use a comfortable line length, adjustable type, optional illustration and text reflow. Highlight the current sentence and optionally the spoken word. Keep the playback cursor, selected word and reading bookmark separate. Selecting a word must never seek. Manual scrolling suspends auto-follow until the learner presses Follow. Pause on inspection is configurable. Resume from the saved sentence and audio position.

**Inspect.** A click opens a contextual gloss. Expand to dictionary form, inflection, function, governing word, applicable rule, full paradigm with selected cell, and a contrasting example. Sentence view shows clauses, implicit subjects, agreement and dependencies in both a readable outline and optional diagram. Explain function words too. Use a multiword gloss when the meaning belongs to a phrase. Label unresolved interpretations and avoid assessing them.

**Compare.** Anchor the left passage to the same event in a second version. Highlight affected words and explain downstream changes. Switching versions pauses audio and seeks to the aligned event. When alignment is coarse, show the whole scene. Never transfer millisecond offsets between recordings.

**Practice.** After a first listen offer a short set from the passage. Allow skipping, replaying or starting practice directly. Start with comprehension, then a form choice, typed production and a new example. Listening-only tasks hide the transcript until requested. Explain correct responses as well as errors. Give a retry and record how much help was used. End with a return to the story at the same location.

**Desktop and mobile.** Space toggles play, arrows step sentences, R replays, Enter inspects and Escape closes the inspector. Suppress shortcuts during text entry and IME composition. Support keyboard navigation by paragraph and word, screen readers, high contrast and scalable text. On narrow screens replace the outline with a drawer, inspector with a bottom sheet and comparison columns with aligned stacked passages. Keep playback controls above the keyboard and restore selection after rotation. Expose equivalent actions without hover or gestures.

### The first engineering experiment

Render native flowing paragraphs with stable range maps. Try WinUI RichTextBlock with runs and native text position mapping, Android TextView with spans and iOS UITextView with attributed strings. These are candidate implementations to benchmark. Virtualize paragraphs, avoid a control per token and patch only changed highlights. Use the audio clock for cue selection. Ignore stale playback events after a track switch.

Prove word selection alongside drag-to-copy, line wrapping, punctuation, focus and spoken feedback. Test a 5,000-word chapter at 100% and 200% font scale, combining marks, repeated words and a narrow viewport. Measure pointer-to-inspector delay and playback drift on named hardware. Aim for <100 ms cached lookup and <150 ms cue drift under ordinary playback. These are proposed targets. If native mapping fails, replace the handler before expanding scope.

## 3. Learning paths

A path references content and defines a destination, skills, preferred registers and independent assessment tasks. It never duplicates the book. Track reading and listening separately. Keep grammatical accuracy, vocabulary recognition and independent comprehension visible as separate measures.

| Destination | First material | Progression | Evidence of transfer |
|---|---|---|---|
| Ukrainian regional news | Original fictional notices about a tram diversion, weather or a library opening | Named places, dates, numbers, reported speech, headlines, then natural-speed bulletins | Hear a fresh report once and identify what changed, where, when and who said so |
| Ukrainian culture and identity | Family stories set in specific communities and accessible folktales | Franko, Nechui-Levytskyi, then selected historical prose and poetry with context | Follow an unadapted scene, distinguish narrator from character and explain a cultural reference |
| Classical Latin prose | Original domestic stories and short fables | Caesar with clause boundaries, then continuous sections without hints | Recover who did what, follow pronouns and reconstruct indirect speech in a fresh paragraph |
| Latin oratory | Short addresses with marked clauses | Cicero with the main clause revealed first, then the full period | Identify the main assertion, subordinate reasoning and rhetorical question |
| Biblical Latin | Short narrative episodes | A named Vulgate edition, then continuous chapters and more difficult genres | Read a fresh pericope, track speakers and paraphrase the events |

For Ukrainian, let the learner select region and themes. Commission or author cultural notes with sources and Ukrainian editorial review. Preserve regional forms and label historical spelling. Avoid silently rewriting authentic prose. For news, store region, publication date and source link. Fictional bulletins always carry a visible practice label. Use licensed recordings for in-app authentic listening or open the publisher externally. An external task can use a learner self-report. Never infer that a link click proves comprehension.

Latin paths share vocabulary but differ in author, period, syntax and reading goals. Retain book/chapter/section or book/chapter/verse references. Keep verse boundaries independent of sentence boundaries. Offer optional macrons and separate Classical and Ecclesiastical tracks when recordings exist. Label reconstructed or synthetic voices. A missing track is shown as unavailable.

## 4. Runtime design

| Project | Owns | Allowed dependencies |
|---|---|---|
| Reader.Domain | IDs, morphology, analyses, answer evidence, scheduling rules | Base .NET only |
| Reader.Application | OpenPassage, InspectToken, CompareVersions, StartPractice, GradeAttempt, ResumeSession, ChooseNext | Domain and its own interfaces |
| Reader.Packages | JSON DTOs, validation, archive installation and local indexes | Application, Domain |
| Reader.Storage | SQLite repositories, transactions, migrations, profile export | Application, Domain |
| Reader.App | MAUI views, MVVM, composition root, platform handlers | Application and adapters at assembly boundaries |
| compiler/ | Python importers, transforms, review, validation and packaging | Versioned schemas and shared fixtures only |
| contracts/ | JSON Schema, examples, invalid fixtures and expected grading results | No executable dependencies |

Use plain dependency injection. The application defines IBookStore, IProfileStore, IAudioTransport and IClock. Expose a typed ReaderState with edition, variant, passage, selection, playback, follow mode and inspector state. Pass logical IDs across boundaries. Keep platform objects, pixels and native offsets out of the domain. Use cancellation on navigation. Store a generation ID with each playback session. UI events dispatch commands, and state updates return to the UI thread in the host.

**Local storage.** Install immutable resources by package ID and revision. Build a disposable search index from validated content. Use a separate SQLite database for private state. Persist profiles, path subscriptions, settings, bookmarks, saved lexemes and senses, attempts, skill summaries, review due dates and migrations. An attempt records a unique ID, time in UTC, exact package revision, item, selected answer or optional typed response, mode, hint use, result and rubric version. Commit the attempt and resulting schedule once in one transaction. Replaying an event ID is idempotent. Never require raw answer retention. Offer export and deletion. Cross-device sync is deferred.

## 5. Portable book format

A .readpack is a ZIP of UTF-8 JSON and media. A work has editions. Each edition has variants containing ordered passages, sentences, tokens and spans. A shared scene ID connects versions even when a sentence splits. Source anchors can include page, section, verse range or timecode. Original works authored for the course get their own edition.

```text
manifest.json               schema version, minimum reader, IDs, languages, files and hashes
rights.json                 provenance, terms, attribution, approval per resource
variants/base/01.json       ordered paragraphs, tokens, spans, analysis and source anchors
variants/past/01.json       reviewed retelling
alignments.json             many-to-many scene and optional token correspondences
lexicon.json                senses, paradigms, rules and examples used here
practice/01.json            prompts, accepted analyses, explanations and scoring policy
media/01.m4a                one recording for a declared variant and voice
cues/01.json                sentence and optional word times for that exact track
```

Example sentence record for contract design, with references resolved elsewhere in a pack.

```json
{
  "id": "uk.s1",
  "scene": "handover",
  "text": "Олена дає сестрі книжку.",
  "tokens": [
    {"id":"t1","range":[0,5],"sense":"uk.olena.1","features":{"Case":"Nom"},"head":"t2","rel":"nsubj","why":"uk.giver"},
    {"id":"t2","range":[6,9],"sense":"uk.give.1","features":{"Tense":"Pres","Person":"3","Number":"Sing"},"head":null,"rel":"root","why":"uk.present"},
    {"id":"t3","range":[10,16],"sense":"uk.sister.1","features":{"Case":"Dat","Number":"Sing"},"head":"t2","rel":"iobj","why":"uk.recipient"},
    {"id":"t4","range":[17,23],"sense":"uk.book.1","features":{"Case":"Acc","Number":"Sing"},"head":"t2","rel":"obj","why":"uk.theme"}
  ]
}
```

Use half-open Unicode scalar offsets over NFC text in the package. Preserve the original source snapshot separately. Whitespace and punctuation remain in the text. IDs are scoped to the sentence. Resolve display ranges through explicit maps for UTF-16, grapheme clusters, inserted stress accents and macrons. Never slice displayed strings with stored scalar offsets. Include a test with a non-BMP character before a marked word. Store sentence-local alternatives as complete analyses, so incompatible features cannot be combined. Separate morphological candidates from the interpretation in this sentence. Use a Universal Dependencies subset plus namespaced extensions for teaching concepts.

Audio uses track-local integer milliseconds with start inclusive and end exclusive. Permit pauses. Validate bounds, ordering and the corresponding spoken text revision. Fall back to sentence highlighting when word alignment is unreliable. Permit silent books and images with alt text.

**Installation and updates.** Reject unsafe archive paths, links, duplicate or case-colliding entries, excessive uncompressed sizes, unsupported schema majors, invalid references and bad hashes. Stage and validate before activation. Keep the previous edition if installation fails. Hashes check integrity. Authenticate publisher releases separately before enabling automatic downloads. Keep stable IDs across corrections, supply explicit remaps for changed passages and retain unresolved bookmarks. Pin an active session to its revision. Keep prior assessment evidence when text changes, retire superseded items and never migrate by sentence ordinal alone.

## 6. Grammar, feedback and adaptation

**The same scene in two languages.** In Ukrainian, “Олена дає сестрі книжку.” In Latin, “Iūlia sorōrī librum dat.” Both show a girl giving her sister a book. Highlight the giver, recipient and gift. Use language-specific examples and paradigms under a shared semantic label. Do not award Ukrainian mastery for success in Latin.

| Change | Ukrainian | Latin | What to notice |
|---|---|---|---|
| Change the giver and use past narrative | Петро дав сестрі книжку. | Mārcus sorōrī librum dedit. | Compare with Олена дала and Iūlia dedit. Ukrainian past singular marks gender here. Latin dedit stays the same. |
| Make the sister the subject | Сестра бере книжку. | Soror librum capit. | The same person now appears in the nominative. The viewpoint changes. |
| Change the recipient | Олена дає братові книжку. | Iūlia frātrī librum dat. | Transfer the role to a new noun. Ukrainian брату is also valid here. |

**Controlled variants.** Begin with one primary change for each pair. Store intent, anchor scene, changed participants, dependent edits, semantic differences and review status. Changing tense can require a different aspect or adverb. A change in case generally requires a different construction. Use linked events such as giving, receiving and speaking with someone for case practice. Preserve recurring names, facts and timeline across the scene. Curate a few useful variants and compose exercises from them. Avoid a Cartesian product of all grammatical features.

**Teaching cards.** Each rule has a plain-language explanation, precise grammatical statement, governing context, applicable forms, counterexample, paradigm and optional exceptions. A token binds to an explanation of its role in this instance. A learner can open the rule from the story or the exercise. Compilation fails if a tested construction lacks an explanation for its accepted answers or defined distractors.

### Grading decisions

1. Declare the task explicitly. Restoring the exact recorded wording, supplying any grammatical form of a lemma, naming a case and translating freely are different tasks. Use deterministic scoring for constrained tasks. Defer unrestricted translation grading.
2. Normalize NFC, surrounding spaces and configured apostrophe variants. Ignore optional Ukrainian stress or Latin vowel length only when the exercise allows it. Preserve letters such as ї, й and є. A macron-sensitive item must explain its convention before submission.
3. Compare against the curated set of valid answers, then evaluate plausible analyses against the required features. If several readings fit, accept any licensed reading. Exclude ambiguous items when the target distinction is invisible. For example, Latin puellae can express multiple cases. Ask for the syntactic function in context if the ending alone cannot establish mastery.
4. Report what the response demonstrates. Use outcomes correct, partially correct, retry or unassessable. No credit for properties supplied by the prompt. Do not infer a mental error from a single surface form. Offer a follow-up question when necessary.
5. Give immediate explanatory feedback. For an unrecognized form offer the expected answer, comparison and a self-review option. A valid alternative in a verbatim listening task gets separate feedback for grammar and fidelity. Flag disputed items locally for later export.

**Worked feedback.** In “Олена дає ___ книжку” with сестра supplied, сестру is a valid accusative. Show “You formed the accusative singular of сестра. Who receives the book? Use the dative сестрі for the recipient. Книжку already names the gift.” Ask the learner to select the recipient case and try the ending again. If they correctly identify dative but miss the spelling, credit case selection and schedule form production. If they type сестрі first, explain the same rule and show why the form is dative here even though it can also be locative elsewhere.

### First scheduling policy

Track evidence by language, concept, construction and mode. Keep recognition, independent production, reading and listening separate. Record exposure, assisted success and first-try independent success separately. Store the underlying work and scene to avoid counting close variants as independent transfer.

Start with a transparent review ladder of 1, 3, 7, 14 and 30 days. A first independent success on a fresh example advances one step. An assisted success triggers a new example the next day. A miss gets an explanation, a delayed retry after two other items if available and a next-day review. Only the missed dimension moves back one step. Ambiguous or disputed items never penalize the learner. These intervals are provisional product defaults.

For the next reading, filter for installed content, selected goal, required audio and prerequisites. Rank candidates by learner choice, high familiar vocabulary coverage, one useful weak construction and novelty. Show why a passage was suggested. Let learners override it. Use authored sequence for cold start. If the library lacks a suitable variant, return to the base passage with optional hints. Reserve unseen scenes for checkpoints and report progress as observed counts, for example “4 of 5 new recipients formed correctly without hints.” Do not derive a CEFR certification from exercise scores.

## 7. Content production

Run a Python CLI with explicit stages and a review queue. Start with manually authored UTF-8 source, then add USFM and TEI adapters. Keep OCR behind a separate adapter. Preserve a source snapshot, reference coordinates and transformations. Mark machine suggestions as drafts.

| Stage | Output and validation |
|---|---|
| Acquire | Snapshot, source URL, revision, hash, contributor and rights record. Block publication when terms are unresolved. |
| Structure | Chapter, paragraph, scene and reference anchors. Keep verse and sentence spans independent. |
| Adapt | Draft an abridgement or targeted variant against a scene outline, controlled vocabulary and grammar objectives. Record changes. |
| Analyze | Generate candidate morphology, syntax, senses and stress. Review uncertain forms, clause structure and language-specific exceptions. |
| Teach | Bind reusable rules, contextual explanations, paradigms, glosses, answer alternatives and distractor feedback. |
| Narrate | Freeze the spoken script, record or synthesize, align timestamps and review stress, pronunciation and pauses. |
| Review | Check meaning, natural usage, every assessed response, audio, contributor terms and all source labels. Require a named reviewer for public releases. |
| Package | Validate cross-references and constraints, run golden exercises, emit deterministic archive and attribution page. |

Every stage caches by input hashes, stage version, configuration and relevant provider, model or prompt revision. Keep accepted outputs so rebuilding from frozen artifacts requires no inference. Correcting a gloss invalidates dependent explanations and exercises, leaving unchanged audio alone. Editing spoken wording invalidates narration and cues for that audio unit. A different voice creates a new track. Use explicit regeneration for changed model settings. No build work occurs when a learner opens a book.

Candidate linguistic references include [UD Ukrainian IU](https://universaldependencies.org/treebanks/uk_iu/) and [UD Latin PROIEL](https://universaldependencies.org/treebanks/la_proiel/index.html). PROIEL includes material from the Vulgate, Caesar and Cicero. Use these to evaluate annotation coverage. Check each corpus, model and derived asset licence separately before importing or shipping data.

## 8. Source register and publication policy

Discovery snapshot, 21 December 2026. The first release uses original miniature stories. The first external import should be a short Vulgate passage because the source provides structured text and an explicit rights statement.

| Source | Proposed use | Acquisition and rights decision |
|---|---|---|
| [Franko, Лисичка і Журавель](https://uk.wikisource.org/wiki/Твори_%28Франко,_1956–1962%29/7/Лисичка_і_Журавель) | Early folktale retelling with paired visits, food and hospitality | This transcription belongs to a later collected edition. Trace the underlying tale to an early printing, or follow applicable transcription and edition terms. Keep editorial additions out of the base text. |
| [Nechui-Levytskyi, Кайдашева сім'я](https://uk.wikisource.org/wiki/Кайдашева_сім%27я) | Domestic dialogue, social history and authentic prose | The bibliography identifies an 1887 edition. Locate and check the scan before transcription. Record which textual version was chosen. |
| [Shevchenko, Кобзар](https://uk.wikisource.org/wiki/Кобзар) | Cultural and literary extension, recitation | Select a named historical edition. Preserve line breaks and historical forms. Label modernization separately. |
| [Suspilne Kyiv video](https://suspilne.media/kyiv/video/) | Regional listening destination | Open the original publisher page externally. Obtain permission or another clear reuse basis before importing text, video, audio or adaptations. |
| [The Beginner’s Cæsar](https://www.loc.gov/item/00002596/) | Graded Latin bridge | Library of Congress scan. Transcribe a small selection and proofread against page images. Distinguish the school reader from Caesar’s original. |
| [Cicero, Orationes quaedam selectae](https://www.loc.gov/item/tmp91000196/) | Speeches and rhetorical structure | Library of Congress identifies the collection as public domain. Verify the speech and page range from the scan and check editorial material for target territories. |
| [Perseus canonical Latin](https://github.com/PerseusDL/canonical-latinLit) | Machine-readable classical texts | Pin a commit, read TEI headers and retain canonical references. Repository displays CC BY-SA 4.0. Establish applicable terms per file and keep licensed adaptations identifiable. |
| [Clementine Vulgate, latVUC](https://ebible.org/Bible/details.php?id=latVUC) | Biblical Latin, start with Luke 15:3–7 | eBible marks this edition public domain and offers USFM. Preserve its identifiers and numbering. Inspect book markers and any notes before adapting. |

[The Norwegian government’s copyright overview](https://www.regjeringen.no/no/tema/kultur-idrett-og-frivillighet/opphavsrett/innsiktsartikler/Opphavsrett1/id2000944/) gives the general EEA term of life plus 70 years. This is an initial filter. A US collection label alone does not settle reuse in Norway or worldwide. Record the work, edition, translator, editor, transcription, illustrations, recordings, generated voice terms and any imported annotations independently. Keep the evidence URL, date checked, territories, permitted uses, attribution and share-alike requirements. Separate original, public-domain, licensed, link-only and unresolved resources. Fail a distributable build containing unresolved or link-only payloads. This register identifies candidates and does not clear a finished edition for publication.

## 9. Codex handoff

Copy this file into the repository as docs/architecture.md and start with the following task.

> Read docs/architecture.md and existing project instructions. Implement the first end-to-end reader slice. Start with Python tests for a minimal book compiler, then the implementation. Write failing C# contract and behavior tests before the corresponding reader code. Use two short original stories about handing over a book, one Ukrainian and one Latin, with three to five sentences each, one linked contrast and an unseen transfer item per language. Keep the content outside the C# app. Do not call external AI services or fetch books during the build.
>
> Define the smallest versioned schema that can represent the slice. Create shared valid and malformed fixtures. Compile both packs and consume the actual generated archives in C# integration tests. Build the native flowing-text experiment first, then connect import, resume, audio, word inspection, explanations, comparison, choice and typed practice, partial feedback and SQLite progress. Use a short original recording if available, otherwise clearly label any synthetic demo and leave pronunciation review open. A fake clock is appropriate for automated tests. A silent or simulated track cannot pass the narrated playback acceptance test.
>
> Target Windows first. Keep the core test suite runnable without MAUI workloads. Attempt an Android smoke build and record device checks separately. If the environment cannot run a platform, finish portable work and supply exact outstanding build and manual verification steps. Record toolchain versions, test commands, results and unresolved issues. Defer accounts, sync, remote catalogue, subscription logic, OCR, live generation and automated free-form grading.

### Acceptance tests for the slice

- A clean build creates two importable packs. Repacking frozen inputs produces the same bytes using the pinned toolchain. A gloss edit preserves the recording hash.
- A malformed pack with dangling token IDs, a broken cue, corrupt media hash or an escaping path cannot replace a working edition.
- On Windows the learner can import, disconnect, read, play, seek, inspect and resume after restarting. Selecting a word leaves the audio cursor alone. Changing speed keeps cues synchronized.
- Highlighting survives font scaling and optional marks. Keyboard commands do not intercept typed Ukrainian. Copying a phrase preserves punctuation. Screen-reader navigation can reach explanations.
- A choice exercise can turn into typed practice without duplicating the source sentence. Both брату and братові work in the specified recipient task. A valid alternative in a verbatim task receives distinct feedback.
- An ambiguous Latin form never produces a false case diagnosis. A hint-assisted retry does not erase an initial miss. Reopening an attempt does not award credit twice. The scheduler selects a different scene for transfer.
- Upgrading a book preserves the bookmark via a stable ID or explicit remap. Rejected updates leave the current book readable.
- On Android, use the same pack and domain tests. Check touch selection, bottom sheet, rotation and background/resume on a device or emulator. Record the result as pending until exercised.

### Subsequent milestones

1. Complete native reader hardening and accessible comparison. Validate real narration with Ukrainian and Latin reviewers.
2. Import a short USFM selection, then an early Ukrainian prose scan with a verified source record. Test verse and page anchors, editorial corrections and pack updates.
3. Add reviewed AI-assisted compilation, richer paradigms and targeted variants. Track editor time and corrections per released passage.
4. Expand goal paths with unseen checkpoints and authorized contemporary audio. Evaluate comprehension on unfamiliar material before expanding the catalogue.
5. Complete Android release testing and iOS host work. Add optional export or sync only after stable progress migrations.


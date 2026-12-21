# Portable practice

Create a `PracticeSession` with a loaded `PracticeItem`, the passage bookmark, and a curated `PracticePolicy`. Use the same `Prompt` for choice and typed modes. Display the session's shuffled `Choices` and submit a choice by index, or accept text through `SubmitTyped`. Use `RevealHint` to reveal one hint at a time. Resume the passage using `ReturnBookmark`.

Supply the distractors and their explanations, hints, and optional recorded target when creating the session. A distractor receives partial feedback. In a verbatim task, another accepted grammatical answer receives separate fidelity feedback. Supply an ambiguity explanation when the prompt cannot distinguish the intended reading. Such attempts return `Unassessable` with no expected answer.

The application trims surrounding whitespace and normalizes to Unicode NFC. The policy can also permit apostrophe variants, optional stress, or optional vowel length. Describe the convention in the prompt when it matters to the exercise. Each attempt records the mode, outcome, expected answers when assessable, explanation, hint use, and whether it followed an earlier submission. Attempts stay in order for the lifetime of the session.

Run the standalone portable checks with `dotnet run --project tests/Reader.Practice.Checks`.

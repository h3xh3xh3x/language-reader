using System.Diagnostics;
using Reader.Application;
using Reader.Domain;
using Reader.Packages;
using Reader.Storage;

var root = Path.Combine(Path.GetTempPath(), "reader-session-" + Guid.NewGuid().ToString("N"));
try
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(directory.FullName, "compiler/build_packs.py")))
        directory = directory.Parent ?? throw new DirectoryNotFoundException("Could not locate the pack compiler.");

    Directory.CreateDirectory(root);
    var store = new ReadpackStore(Path.Combine(root, "installed"));
    var db = Path.Combine(root, "profile.db");
    IProfileStore profile = new SqliteProfileStore(db);
    foreach (var language in new[] { "uk", "la" })
    {
        var pack = Path.Combine(root, language + ".readpack");
        var start = new ProcessStartInfo("python") { WorkingDirectory = directory.FullName, UseShellExecute = false };
        foreach (var arg in new[] { "compiler/build_packs.py", $"compiler/samples/{language}.json",
                     pack, "--narration", $"narration/{language}" })
            start.ArgumentList.Add(arg);
        using var build = Process.Start(start) ?? throw new InvalidOperationException("Could not start pack compiler.");
        build.WaitForExit();
        Check(build.ExitCode == 0, $"{language} compiler exit {build.ExitCode}");
        using var source = File.OpenRead(pack);
        var book = store.Install(source);
        using var audio = store.OpenAudio(book);
        Check(audio is { Length: > 44 }, $"{language} real WAV");

        const int generation = 4;
        var reader = new ReaderSession(book, generation);
        var sentence = reader.Passage[0];
        var token = sentence.Tokens[0];
        var parts = PassageText.Split(sentence);
        Check(string.Concat(parts.Select(part => part.Text)) == sentence.Text, "Preserve source punctuation and Unicode");
        Check(parts.First(part => part.TokenId == token.Id).Text == reader.Inspect(sentence.Id, token.Id)?.Surface,
            "Independent native offsets and inspector surface");
        if (language == "uk")
            Check(parts.First(part => part.TokenId == token.Id).Text == "Олена", "Scalar offsets after astral emoji");
        var cues = book.Audio!.Cues;
        var originalCue = reader.ActiveCue; // The first real cue may start at zero.
        reader.UpdatePlayback(generation - 1, cues[1].StartMs, true);
        Check(reader.PositionMs == 0 && reader.ActiveCue == originalCue && !reader.IsPlaying &&
            reader.SentenceId == sentence.Id, "Ignore stale track events");
        reader.UpdatePlayback(generation, cues[1].StartMs, true);
        Check(reader.ActiveCue == cues[1].SentenceId && reader.SentenceId == cues[1].SentenceId, "Follow active cue");
        reader.UpdatePlayback(generation, cues[1].EndMs - 1, true);
        Check(reader.ActiveCue == cues[1].SentenceId, "Cue end is exclusive");
        reader.SetFollow(false);
        reader.UpdatePlayback(generation, cues[2].StartMs + 3, true);
        Check(reader.SentenceId == cues[1].SentenceId, "Manual reading stays separate");
        var position = reader.PositionMs;
        reader.Inspect(sentence.Id, token.Id);
        Check(reader.PositionMs == position, "Inspection preserves clock");
        Check(reader.Comparison().Count == 0 && reader.SwitchVariant() is null && reader.Variant == "base",
            "Unaligned scene does not jump to an unrelated event");
        reader.GoTo(cues[0].SentenceId);
        var comparison = reader.Comparison();
        Check(comparison.Count > 0 && comparison.All(line => line.Scene == reader.Scene), "Compare aligned event");
        var target = comparison[0];
        var extra = target with { Id = target.Id + "-part-two" };
        var variants = book.Variants.ToDictionary();
        variants["past"] = new BookVariant("past", [target, extra]);
        var splitBook = book with
        {
            Variants = variants,
            Alignments = [new Alignment(reader.SentenceId, extra.Id, target.Scene), .. book.Alignments],
        };
        var split = new ReaderSession(splitBook, generation);
        Check(split.Comparison().Select(line => line.Id).SequenceEqual(new[] { target.Id, extra.Id }),
            "Split alignment keeps all targets in reading order");
        split.SwitchVariant();
        Check(split.SentenceId == target.Id, "Split alignment opens at the first target");
        var anchor = reader.SentenceId;
        var pastSeek = reader.SwitchVariant();
        Check(pastSeek is null && reader.Variant == "past" && !reader.IsPlaying && reader.Scene == comparison[0].Scene,
            "Pause and navigate the comparison scene");
        reader.UpdatePlayback(generation, cues[2].StartMs, true);
        Check(!reader.IsPlaying && reader.PositionMs == 0, "Base events cannot bleed into the comparison");
        Check(reader.SwitchVariant() == cues[0].StartMs && reader.SentenceId == anchor, "Seek by alignment when returning to base");
        Check(reader.Replay() == cues[0].StartMs, "Replay targets the reading sentence");
        reader.UpdatePlayback(generation, cues[0].StartMs + 30, false);
        var restored = new ReaderSession(book, generation + 1, reader.Capture());
        Check(restored.PositionMs == cues[0].StartMs + 30 && restored.SentenceId == anchor && !restored.Follow &&
            !restored.IsPlaying, "Restore reading, exact audio position and follow independently");
        Check(restored.Inspection?.Surface == reader.Inspection?.Surface && restored.Inspection is not null,
            "Restore the selected word separately");
        Check(book.Lexicon.Values.Any(sense => !string.IsNullOrWhiteSpace(sense.Paradigm)), "Paradigm survives import");

        var launch = BookPractice.Start(book, new Bookmark(book.WorkId, book.EditionId, book.Revision, anchor), profile);
        Check(launch.Session.ReturnBookmark.SentenceId == anchor && launch.CanChoose,
            "Practice anchors the reading sentence and offers authored choices");
        var item = book.Practice.Single();
        Check(item.Hints.Count == 2 && launch.Session.RevealHint() == item.Hints[0], "Authored hints reach practice");
        var choice = item.Distractors[0];
        var choiceIndex = Array.IndexOf(launch.Session.Choices.ToArray(), choice.Answer);
        var miss = launch.SubmitChoice(choiceIndex);
        Check(miss.Result == PracticeResult.Partial && miss.Explanation == choice.Explanation,
            "Authored distractor feedback survives import");
        var retry = launch.SubmitTyped(item.Accepted.Last());
        Check(retry.Result == PracticeResult.Correct && retry.IsRetry && retry.UsedHint,
            "Typed retry uses the same prompt and hint history");
        Check(profile.GetSchedule(launch.Skill(PracticeMode.Choice))?.Misses == 1 &&
            profile.GetSchedule(launch.Skill(PracticeMode.Typed))?.AssistedSuccesses == 1,
            "Recognition miss and assisted production are scheduled independently");
        var legacyBook = book with { Practice = [item with { Distractors = [] }] };
        Check(!BookPractice.Start(legacyBook, launch.Session.ReturnBookmark, profile).CanChoose,
            "A legacy item with only accepted forms cannot award recognition credit");
        var nextItem = item with { Id = item.Id + "-new", Scene = item.Scene + "-new", Prompt = "New transfer prompt" };
        var alternateBook = book with { Practice = [item, nextItem] };
        var faulting = new LostAcknowledgementProfile(profile);
        var fresh = BookPractice.Start(alternateBook, launch.Session.ReturnBookmark, faulting);
        Check(fresh.Session.Prompt == nextItem.Prompt, "Prefer an unseen transfer scene");
        try
        {
            fresh.SubmitTyped(nextItem.Accepted[0]);
            throw new InvalidOperationException("Expected an interrupted attempt acknowledgement.");
        }
        catch (IOException) { }
        Check(fresh.HasPending && fresh.RetryPending()?.Result == PracticeResult.Correct && !fresh.HasPending,
            "Recover the graded attempt after an interrupted acknowledgement");
        Check(faulting.Submissions.Count == 2 && faulting.Submissions[0] == faulting.Submissions[1] &&
            faulting.Submissions[0].SelectedChoice is null &&
            profile.GetSchedule(fresh.Skill(PracticeMode.Typed))?.IndependentSuccesses == 1,
            "Retry reuses the event, omits typed text and awards credit only once");

        profile.SavePosition(restored.ReadingPosition);
        var settings = new ReaderSettings(1.25, 0.9, false);
        profile.SaveSettings(settings);
        IProfileStore restarted = new SqliteProfileStore(db);
        var opened = restarted.GetPosition()!;
        var recovered = ReaderResume.FromPosition(book, opened, settings.FollowAudio, store, out var unresolved);
        Check(restarted.GetSettings() == settings && recovered.SentenceId == anchor &&
            recovered.PositionMs == restored.PositionMs && !recovered.Follow && !unresolved,
            "Restart restores settings and audio");
        var upgraded = book with { Revision = book.Revision + 1 };
        var revisionResume = ReaderResume.FromPosition(upgraded, opened, settings.FollowAudio, store, out unresolved);
        Check(revisionResume.SentenceId == anchor && revisionResume.PositionMs == 0 && !unresolved,
            "Keep a stable bookmark and discard audio offsets after revision changes");
        var removed = upgraded.Variants.ToDictionary();
        removed["base"] = new BookVariant("base", book.Variants["base"].Sentences.Skip(1).ToArray());
        var future = upgraded with { Variants = removed };
        var fallback = ReaderResume.FromPosition(future, opened, settings.FollowAudio, store, out unresolved);
        Check(unresolved && fallback.SentenceId != anchor, "Identify a missing upgrade bookmark");
        var replacement = new ReaderSession(future, generation, fallback).ReadingPosition;
        var protectedPosition = new ReadingPositionWriter(restarted, unresolved, readFailed: false);
        protectedPosition.Save(replacement, explicitNavigation: false);
        Check(restarted.GetPosition() == opened, "Startup and suspension preserve an unresolved durable bookmark");
        new ReadingPositionWriter(restarted, unresolvedBookmark: false, readFailed: true)
            .Save(replacement, explicitNavigation: true);
        Check(restarted.GetPosition() == opened, "A failed read cannot overwrite the durable bookmark");
        protectedPosition.Save(replacement, explicitNavigation: true);
        Check(restarted.GetPosition() == replacement, "Explicit navigation can replace an unresolved bookmark");
    }
    Check(profile.ListPositions().Count == 2, "Library can reopen both visited editions");
    Console.WriteLine("Reader session checks passed for Ukrainian and Latin narrated packs.");
    return 0;
}

catch (Exception error)
{
    Console.Error.WriteLine($"Reader session checks failed. {error}");
    return 1;
}
finally
{
    if (Directory.Exists(root))
        Directory.Delete(root, recursive: true);
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class LostAcknowledgementProfile(IProfileStore profile) : IProfileStore
{
    public List<PracticeEvent> Submissions { get; } = [];
    public bool RecordAttempt(PracticeEvent practice)
    {
        Submissions.Add(practice);
        var stored = profile.RecordAttempt(practice);
        if (Submissions.Count == 1)
            throw new IOException("Simulated lost acknowledgement after the commit.");
        return stored;
    }

    public ReaderSettings GetSettings() => profile.GetSettings();
    public void SaveSettings(ReaderSettings settings) => profile.SaveSettings(settings);
    public ReadingPosition? GetPosition() => profile.GetPosition();
    public ReadingPosition? GetPosition(string workId, string editionId) => profile.GetPosition(workId, editionId);
    public IReadOnlyList<ReadingPosition> ListPositions() => profile.ListPositions();
    public void SavePosition(ReadingPosition position) => profile.SavePosition(position);
    public ReviewSchedule? GetSchedule(SkillKey skill) => profile.GetSchedule(skill);
    public TransferExample? ChooseTransfer(SkillKey skill, IEnumerable<TransferExample> candidates) =>
        profile.ChooseTransfer(skill, candidates);
}

using System.Diagnostics;
using Reader.Application;
using Reader.Domain;
using Reader.Packages;

var root = Path.Combine(Path.GetTempPath(), "reader-session-" + Guid.NewGuid().ToString("N"));
try
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (!File.Exists(Path.Combine(directory.FullName, "compiler/build_packs.py")))
        directory = directory.Parent ?? throw new DirectoryNotFoundException("Could not locate the pack compiler.");

    Directory.CreateDirectory(root);
    var store = new ReadpackStore(Path.Combine(root, "installed"));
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
    }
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

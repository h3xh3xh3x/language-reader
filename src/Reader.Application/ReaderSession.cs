using Reader.Domain;

namespace Reader.Application;

public sealed record WordSelection(string SentenceId, string TokenId);

public sealed record ReaderResume(
    string Variant, string SentenceId, int PositionMs, bool Follow,
    WordSelection? BaseSelection, WordSelection? PastSelection)
{
    public static ReaderResume FromPosition(
        BookRevision book, ReadingPosition? position, bool follow, IBookStore store, out bool unresolvedBookmark)
    {
        unresolvedBookmark = false;
        if (position is null || position.Bookmark.WorkId != book.WorkId ||
            position.Bookmark.EditionId != book.EditionId)
            return new("base", book.Variants["base"].Sentences[0].Id, 0, follow, null, null);

        var bookmark = position.Bookmark;
        var sameRevision = bookmark.Revision == book.Revision;
        var resolved = sameRevision ? bookmark : store.ResolveBookmark(bookmark);
        var sentenceId = resolved.Revision == book.Revision ? resolved.SentenceId : bookmark.SentenceId;
        var variant = book.Variants.Values.FirstOrDefault(version => version.Sentences.Any(line => line.Id == sentenceId));
        var sameSentence = variant is not null;
        unresolvedBookmark = !sameSentence;
        variant ??= book.Variants.GetValueOrDefault(position.VariantId) ?? book.Variants["base"];
        var audioMs = sameRevision && sameSentence && position.VariantId == variant.Id && book.Audio?.Variant == variant.Id
            ? Math.Clamp(position.AudioPositionMs, 0, book.Audio.DurationMs)
            : 0;
        return new(variant.Id, sameSentence ? sentenceId : variant.Sentences[0].Id, audioMs, follow, null, null);
    }
}

public sealed record WordInspection(
    string Surface, string Lemma, string Gloss, string Explanation, string? Paradigm,
    IReadOnlyDictionary<string, string> Features, string Relation, string? GoverningWord);

public sealed class ReadingPositionWriter(IProfileStore? profile, bool unresolvedBookmark, bool readFailed)
{
    public bool UnresolvedBookmark { get; private set; } = unresolvedBookmark;

    public void Save(ReadingPosition position, bool explicitNavigation)
    {
        if (profile is null || readFailed || UnresolvedBookmark && !explicitNavigation)
            return;
        profile.SavePosition(position);
        UnresolvedBookmark = false;
    }
}

public sealed class ReaderSession
{
    private WordSelection? baseSelection;
    private WordSelection? pastSelection;

    public ReaderSession(BookRevision book, int generation, ReaderResume? resume = null)
    {
        Book = book;
        Generation = generation;
        Variant = resume is not null && book.Variants.ContainsKey(resume.Variant) ? resume.Variant : "base";
        SentenceId = Sentences.FirstOrDefault(line => line.Id == resume?.SentenceId)?.Id ?? Sentences[0].Id;
        PositionMs = Math.Clamp(resume?.PositionMs ?? 0, 0, book.Audio?.DurationMs ?? 0);
        Follow = resume?.Follow ?? true;
        baseSelection = resume?.BaseSelection;
        pastSelection = resume?.PastSelection;
        RefreshCue();
    }

    public BookRevision Book { get; }
    public int Generation { get; }
    public string Variant { get; private set; }
    public string SentenceId { get; private set; }
    public int PositionMs { get; private set; }
    public bool Follow { get; private set; }
    public bool IsPlaying { get; private set; }
    public string? ActiveCue { get; private set; }

    public IReadOnlyList<Sentence> Sentences => Book.Variants[Variant].Sentences;
    public string Scene => Sentences.First(line => line.Id == SentenceId).Scene;
    public IReadOnlyList<Sentence> Passage => Sentences.Where(line => line.Scene == Scene).ToArray();
    public AudioTrack? Track => Book.Audio?.Variant == Variant ? Book.Audio : null;
    public WordInspection? Inspection => Describe(Variant == "base" ? baseSelection : pastSelection);
    public ReadingPosition ReadingPosition =>
        new(new Bookmark(Book.WorkId, Book.EditionId, Book.Revision, SentenceId), Variant, Track is null ? 0 : PositionMs);

    public ReaderResume Capture() => new(Variant, SentenceId, PositionMs, Follow, baseSelection, pastSelection);

    public WordInspection? Inspect(string sentenceId, string tokenId)
    {
        var selection = new WordSelection(sentenceId, tokenId);
        var result = Describe(selection);
        if (result is not null)
        {
            if (Variant == "base")
                baseSelection = selection;
            else
                pastSelection = selection;
        }
        return result;
    }

    public void ClearSelection()
    {
        if (Variant == "base")
            baseSelection = null;
        else
            pastSelection = null;
    }

    public void SetFollow(bool follow)
    {
        Follow = follow;
        if (follow && ActiveCue is { } cue)
            SentenceId = cue;
    }

    public void UpdatePlayback(int generation, int positionMs, bool playing)
    {
        if (generation != Generation || Track is not { } track)
            return;

        PositionMs = Math.Clamp(positionMs, 0, track.DurationMs);
        IsPlaying = playing && PositionMs < track.DurationMs;
        RefreshCue();
        if (Follow && ActiveCue is { } cue)
            SentenceId = cue;
    }

    public int? GoTo(string sentenceId)
    {
        if (!Sentences.Any(line => line.Id == sentenceId))
            return null;

        SentenceId = sentenceId;
        return Replay();
    }

    public int? Replay() => Track?.Cues.FirstOrDefault(cue => cue.SentenceId == SentenceId)?.StartMs;

    public IReadOnlyList<Sentence> Comparison() => AlignedPassage(OtherVariant, SentenceId);

    public int? SwitchVariant()
    {
        var destination = OtherVariant;
        var aligned = AlignedPassage(destination, SentenceId);
        if (aligned.Count == 0)
            return null;
        Variant = destination;
        SentenceId = aligned[0].Id;
        IsPlaying = false;
        var seek = Replay();
        PositionMs = seek ?? 0;
        RefreshCue();
        return seek;
    }

    private string OtherVariant => Variant == "base" ? "past" : "base";

    private IReadOnlyList<Sentence> AlignedPassage(string destination, string anchor)
    {
        var targets = Book.Alignments
            .Where(link => (Variant == "base" ? link.Base : link.Past) == anchor)
            .Select(link => destination == "base" ? link.Base : link.Past)
            .ToHashSet(StringComparer.Ordinal);
        var target = Book.Variants[destination].Sentences;
        if (targets.Count == 0)
        {
            var scene = Scene;
            return target.Where(line => line.Scene == scene).ToArray();
        }

        return target.Where(line => targets.Contains(line.Id)).ToArray();
    }

    private WordInspection? Describe(WordSelection? selection)
    {
        var sentence = Sentences.FirstOrDefault(line => line.Id == selection?.SentenceId);
        var token = sentence?.Tokens.FirstOrDefault(word => word.Id == selection?.TokenId);
        if (sentence is null || token is null)
            return null;

        var sense = Book.Lexicon[token.Sense];
        var parts = PassageText.Split(sentence);
        return new WordInspection(parts.First(part => part.TokenId == token.Id).Text,
            sense.Lemma, sense.Gloss, token.Why, sense.Paradigm, token.Features, token.Relation,
            parts.FirstOrDefault(part => token.Head is not null && part.TokenId == token.Head)?.Text);
    }

    private void RefreshCue() => ActiveCue = Track?.Cues
        .FirstOrDefault(cue => cue.StartMs <= PositionMs && PositionMs < cue.EndMs)?.SentenceId;
}

namespace Reader.Domain;

public sealed record BookRevision(
    string WorkId,
    string EditionId,
    int Revision,
    string Language,
    string Title,
    IReadOnlyDictionary<string, BookVariant> Variants,
    IReadOnlyDictionary<string, LexiconSense> Lexicon,
    IReadOnlyList<Alignment> Alignments,
    IReadOnlyList<PracticeItem> Practice,
    AudioTrack? Audio,
    IReadOnlyDictionary<string, string> SentenceRemaps);

public sealed record BookVariant(string Id, IReadOnlyList<Sentence> Sentences);
public sealed record Sentence(string Id, string Scene, string Text, IReadOnlyList<Token> Tokens);
public sealed record Token(string Id, int Start, int End, string Sense,
    IReadOnlyDictionary<string, string> Features, string? Head, string Relation, string Why);
public sealed record LexiconSense(string Lemma, string Gloss, string? Paradigm = null);
public sealed record Alignment(string Base, string Past, string Scene);
public sealed record PracticeItem(string Id, string Scene, string Prompt, IReadOnlyList<string> Accepted, string Explanation)
{
    public IReadOnlyList<string> Hints { get; init; } = [];
    public IReadOnlyList<AuthoredDistractor> Distractors { get; init; } = [];
}
public sealed record AuthoredDistractor(string Answer, string Explanation);
public sealed record AudioTrack(string Path, string Variant, string Voice, int DurationMs, IReadOnlyList<SentenceCue> Cues);
public sealed record SentenceCue(string SentenceId, int StartMs, int EndMs, string TextSha256);
public sealed record Bookmark(string WorkId, string EditionId, int Revision, string SentenceId);

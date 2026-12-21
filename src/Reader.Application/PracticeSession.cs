using System.Text;
using Reader.Domain;

namespace Reader.Application;

public enum PracticeMode { Choice, Typed }
public enum PracticeResult { Correct, Partial, Retry, ValidAlternative, Unassessable }

public sealed record PracticeDistractor(string Answer, string Explanation);

public sealed record PracticePolicy(
    IReadOnlyList<PracticeDistractor> Distractors,
    IReadOnlyList<string> Hints,
    string? VerbatimTarget = null,
    string? AmbiguityExplanation = null,
    bool NormalizeApostrophes = false,
    bool IgnoreAcuteAccent = false,
    bool IgnoreMacron = false);

public sealed record PracticeAttempt(
    PracticeMode Mode,
    PracticeResult Result,
    bool UsedHint,
    bool IsRetry,
    string Explanation,
    IReadOnlyList<string> Expected);

public sealed class PracticeSession
{
    private readonly PracticeItem item;
    private readonly PracticePolicy policy;
    private readonly string[] hints;
    private readonly IReadOnlyList<string> accepted;
    private readonly IReadOnlyList<string> expected;
    private readonly HashSet<string> normalizedAccepted;
    private readonly Dictionary<string, string> distractorExplanations;
    private readonly List<PracticeAttempt> attempts = [];
    private readonly string? verbatimTarget;
    private int hintsRevealed;

    public PracticeSession(PracticeItem item, Bookmark returnBookmark, PracticePolicy policy)
    {
        this.item = item;
        this.policy = policy;
        ReturnBookmark = returnBookmark;
        hints = policy.Hints.ToArray();
        accepted = Array.AsReadOnly(item.Accepted.ToArray());
        normalizedAccepted = accepted.Select(Normalize).ToHashSet(StringComparer.Ordinal);
        verbatimTarget = policy.VerbatimTarget is null ? null : Normalize(policy.VerbatimTarget);
        expected = policy.VerbatimTarget is null ? accepted : Array.AsReadOnly(new[] { policy.VerbatimTarget });
        distractorExplanations = policy.Distractors
            .GroupBy(distractor => Normalize(distractor.Answer), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Explanation, StringComparer.Ordinal);
        var choices = expected.Concat(accepted).Concat(policy.Distractors.Select(distractor => distractor.Answer))
            .DistinctBy(Normalize, StringComparer.Ordinal).ToArray();
        Random.Shared.Shuffle(choices.AsSpan());
        Choices = Array.AsReadOnly(choices);
        HasDistractor = choices.Any(choice =>
        {
            var normalized = Normalize(choice);
            return !normalizedAccepted.Contains(normalized) && normalized != verbatimTarget;
        });
        Attempts = attempts.AsReadOnly();
    }

    public string Prompt => item.Prompt;
    public Bookmark ReturnBookmark { get; }
    public IReadOnlyList<string> Choices { get; }
    public bool HasDistractor { get; }
    public IReadOnlyList<PracticeAttempt> Attempts { get; }

    public string? RevealHint() => hintsRevealed < hints.Length ? hints[hintsRevealed++] : null;

    public PracticeAttempt SubmitChoice(int index) => Grade(Choices[index], PracticeMode.Choice);

    public PracticeAttempt SubmitTyped(string answer) => Grade(answer, PracticeMode.Typed);

    private PracticeAttempt Grade(string answer, PracticeMode mode)
    {
        var normalized = Normalize(answer);
        var isAccepted = normalizedAccepted.Contains(normalized);
        var (result, explanation) = normalized switch
        {
            _ when policy.AmbiguityExplanation is { } ambiguity => (PracticeResult.Unassessable, ambiguity),
            _ when normalized == verbatimTarget || (verbatimTarget is null && isAccepted)
                => (PracticeResult.Correct, item.Explanation),
            _ when isAccepted => (PracticeResult.ValidAlternative,
                $"This form is grammatical. The recording uses {policy.VerbatimTarget}. {item.Explanation}"),
            _ when distractorExplanations.TryGetValue(normalized, out var feedback)
                => (PracticeResult.Partial, feedback),
            _ => (PracticeResult.Retry, item.Explanation)
        };
        var attempt = new PracticeAttempt(mode, result, hintsRevealed > 0, attempts.Count > 0,
            explanation, result == PracticeResult.Unassessable ? [] : expected);
        attempts.Add(attempt);
        return attempt;
    }

    private string Normalize(string answer)
    {
        var normalized = answer.Trim();
        if (policy.NormalizeApostrophes)
            normalized = normalized.Replace('\u2019', '\'').Replace('\u02bc', '\'').Replace('\u2018', '\'');

        if (policy.IgnoreAcuteAccent || policy.IgnoreMacron)
        {
            normalized = normalized.Normalize(NormalizationForm.FormD);
            if (policy.IgnoreAcuteAccent)
                normalized = normalized.Replace("\u0301", "");
            if (policy.IgnoreMacron)
                normalized = normalized.Replace("\u0304", "");
        }

        return normalized.Normalize(NormalizationForm.FormC);
    }
}

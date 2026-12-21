namespace Reader.Domain;

public enum SkillMode { Recognition, Production, Reading, Listening }
public enum ReviewEvidence { IndependentSuccess, AssistedSuccess, Miss, ExposureOnly }

public sealed record SkillKey(string Language, string Concept, string Construction, SkillMode Mode);

public sealed record ReviewSchedule(
    int Step,
    DateTimeOffset DueUtc,
    int IndependentSuccesses,
    int FreshSuccesses,
    int AssistedSuccesses,
    int Misses);

public static class ReviewPolicy
{
    private static readonly int[] ReviewDays = [1, 3, 7, 14, 30];

    public static ReviewSchedule? Apply(
        ReviewSchedule? schedule, ReviewEvidence evidence, bool freshScene, DateTimeOffset occurredAt)
    {
        if (evidence == ReviewEvidence.ExposureOnly)
            return schedule;

        var tomorrow = occurredAt.ToUniversalTime().AddDays(1);
        schedule ??= new ReviewSchedule(-1, tomorrow, 0, 0, 0, 0);
        if (evidence == ReviewEvidence.Miss)
            return schedule with { Step = Math.Max(-1, schedule.Step - 1), DueUtc = tomorrow, Misses = schedule.Misses + 1 };
        if (evidence == ReviewEvidence.AssistedSuccess)
            return schedule with { DueUtc = tomorrow, AssistedSuccesses = schedule.AssistedSuccesses + 1 };

        var practiced = schedule with { IndependentSuccesses = schedule.IndependentSuccesses + 1 };
        if (!freshScene)
            return practiced;

        var step = Math.Min(practiced.Step + 1, ReviewDays.Length - 1);
        return practiced with
        {
            Step = step,
            DueUtc = occurredAt.ToUniversalTime().AddDays(ReviewDays[step]),
            FreshSuccesses = practiced.FreshSuccesses + 1
        };
    }
}

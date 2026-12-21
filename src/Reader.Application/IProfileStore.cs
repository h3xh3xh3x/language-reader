using Reader.Domain;

namespace Reader.Application;

public sealed record ReaderSettings(double TextScale, double PlaybackSpeed, bool FollowAudio);

public sealed record ReadingPosition(Bookmark Bookmark, string VariantId, int AudioPositionMs);

public sealed record PracticeEvent(
    string EventId,
    DateTimeOffset OccurredAt,
    SkillKey Skill,
    string WorkId,
    string EditionId,
    int Revision,
    string SceneId,
    string ItemId,
    string RubricVersion,
    PracticeAttempt Attempt,
    bool Disputed = false,
    string? SelectedChoice = null)
{
    public ReviewEvidence Evidence => (Disputed, Attempt.Result, Attempt.UsedHint || Attempt.IsRetry) switch
    {
        (true, _, _) => ReviewEvidence.ExposureOnly,
        (false, PracticeResult.Correct, false) => ReviewEvidence.IndependentSuccess,
        (false, PracticeResult.Correct, true) => ReviewEvidence.AssistedSuccess,
        (false, PracticeResult.Partial or PracticeResult.Retry, _) => ReviewEvidence.Miss,
        _ => ReviewEvidence.ExposureOnly
    };
}

public sealed record TransferExample(string WorkId, string SceneId, string ItemId);

public interface IProfileStore
{
    ReaderSettings GetSettings();
    void SaveSettings(ReaderSettings settings);
    ReadingPosition? GetPosition();
    ReadingPosition? GetPosition(string workId, string editionId);
    IReadOnlyList<ReadingPosition> ListPositions();
    void SavePosition(ReadingPosition position);
    bool RecordAttempt(PracticeEvent practice);
    ReviewSchedule? GetSchedule(SkillKey skill);
    TransferExample? ChooseTransfer(SkillKey skill, IEnumerable<TransferExample> candidates);
}

using Reader.Domain;

namespace Reader.Application;

public sealed class BookPractice
{
    private const string RubricVersion = "readpack-1.0";
    private readonly BookRevision book;
    private readonly PracticeItem item;
    private readonly IProfileStore profile;
    private PracticeEvent? pending;

    private BookPractice(BookRevision book, PracticeItem item, Bookmark bookmark, IProfileStore profile)
    {
        this.book = book;
        this.item = item;
        this.profile = profile;
        var distractors = item.Distractors.Select(choice => new PracticeDistractor(choice.Answer, choice.Explanation)).ToArray();
        Session = new PracticeSession(item, bookmark, new PracticePolicy(distractors, item.Hints));
    }

    public PracticeSession Session { get; }
    public bool HasPending => pending is not null;
    public bool CanChoose => Session.HasDistractor;
    public int HintCount => item.Hints.Count;

    public static BookPractice Start(BookRevision book, Bookmark bookmark, IProfileStore profile)
    {
        var first = book.Practice[0];
        var candidates = book.Practice.Select(item => new TransferExample(book.WorkId, item.Scene, item.Id));
        var fresh = profile.ChooseTransfer(SkillFor(book, first, PracticeMode.Choice), candidates);
        var item = fresh is null ? first : book.Practice.First(item => item.Id == fresh.ItemId);
        return new BookPractice(book, item, bookmark, profile);
    }

    public SkillKey Skill(PracticeMode mode) => SkillFor(book, item, mode);

    public PracticeAttempt SubmitChoice(int index)
    {
        RequireSaved();
        if (!CanChoose)
            throw new InvalidOperationException("No distinct authored distractor is available.");
        return Save(Session.SubmitChoice(index), Session.Choices[index]);
    }

    public PracticeAttempt SubmitTyped(string answer)
    {
        RequireSaved();
        ArgumentException.ThrowIfNullOrWhiteSpace(answer);
        return Save(Session.SubmitTyped(answer), null);
    }

    public PracticeAttempt? RetryPending()
    {
        if (pending is not { } practice)
            return null;
        profile.RecordAttempt(practice);
        pending = null;
        return practice.Attempt;
    }

    private PracticeAttempt Save(PracticeAttempt attempt, string? selectedChoice)
    {
        pending = new PracticeEvent(Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, Skill(attempt.Mode),
            book.WorkId, book.EditionId, book.Revision, item.Scene, item.Id, RubricVersion, attempt,
            SelectedChoice: selectedChoice);
        return RetryPending()!;
    }

    private void RequireSaved()
    {
        if (pending is not null)
            throw new InvalidOperationException("Retry saving the previous submission first.");
    }

    private static SkillKey SkillFor(BookRevision book, PracticeItem item, PracticeMode mode)
    {
        // Readpack 1.0 has no concept labels. Only the repository's authored items have a known target.
        var recipient = (book.WorkId, item.Id) is ("book-handover-uk", "uk.transfer.1") or
            ("book-handover-la", "la.transfer.1");
        return new SkillKey(book.Language, recipient ? "recipient" : item.Id,
            recipient ? "dative" : book.WorkId, mode == PracticeMode.Choice ? SkillMode.Recognition : SkillMode.Production);
    }
}

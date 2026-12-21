using System.Windows.Input;
using Reader.Application;

namespace Reader.App;

internal sealed partial class ReaderViewModel
{
    public BookPractice? Practice { get; private set; }
    public PracticeMode Mode { get; private set; }
    public PracticeAttempt? Feedback { get; private set; }
    public string? Hint { get; private set; }
    public bool CanStartPractice => !Busy && profile is not null && Session?.Book.Practice.Count > 0;
    public bool CanRevealHint => Practice is { } run && hintsRevealed < run.HintCount;
    public ICommand StartPractice { get; private set; } = null!;
    public ICommand ReturnToReading { get; private set; } = null!;
    public ICommand RevealHint { get; private set; } = null!;
    public ICommand RetrySave { get; private set; } = null!;
    private int hintsRevealed;

    private void InitializePracticeCommands()
    {
        StartPractice = new Command(() => RunPractice(() =>
        {
            if (!CanStartPractice || Session is null || profile is null || Practice is not null)
                return;
            Suspend();
            Practice = BookPractice.Start(Session.Book, Session.ReadingPosition.Bookmark, profile);
            Mode = Practice.CanChoose ? PracticeMode.Choice : PracticeMode.Typed;
            Hint = null;
            Feedback = null;
            hintsRevealed = 0;
        }));
        ReturnToReading = new Command(() => RunPractice(() =>
        {
            if (Practice?.HasPending == true)
                return;
            Practice = null;
            Remember();
        }));
        RevealHint = new Command(() => RunPractice(() =>
        {
            if (Practice?.Session.RevealHint() is { } next)
            {
                Hint = next;
                hintsRevealed++;
            }
        }));
        RetrySave = new Command(RetryPracticeSave);
    }

    public void SetPracticeMode(PracticeMode mode)
    {
        if (Practice is null || Practice.HasPending || mode == PracticeMode.Choice && !Practice.CanChoose)
            return;
        Mode = mode;
        Change();
    }

    public void SubmitChoice(int index) => RunPractice(() =>
    {
        if (Practice is { HasPending: false } run && Mode == PracticeMode.Choice &&
            index >= 0 && index < run.Session.Choices.Count)
            Feedback = run.SubmitChoice(index);
    });

    public void SubmitTyped(string answer) => RunPractice(() =>
    {
        if (Practice is { HasPending: false } run && Mode == PracticeMode.Typed && !string.IsNullOrWhiteSpace(answer))
            Feedback = run.SubmitTyped(answer);
    });

    private void RetryPracticeSave()
    {
        if (Practice?.HasPending != true)
            return;
        RunPractice(() => Feedback = Practice.RetryPending());
    }

    private void RunPractice(Action action)
    {
        Error = null;
        try { action(); }
        catch (Exception)
        {
            Error = Practice?.HasPending == true
                ? "The attempt could not be saved. Retry saving it to continue."
                : "Could not open the practice activity.";
        }
        Change();
    }
}

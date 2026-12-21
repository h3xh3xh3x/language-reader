using Reader.Application;

namespace Reader.App;

public partial class ReaderPage
{
    private BookPractice? displayedPractice;

    private void RenderPractice()
    {
        var run = model.Practice;
        PracticeScroll.IsVisible = run is not null;
        if (run != displayedPractice)
        {
            displayedPractice = run;
            PracticeChoices.SelectedIndex = -1;
            PracticeEntry.Text = string.Empty;
            PracticeChoices.ItemsSource = run?.Session.Choices.ToArray();
            PracticePrompt.Text = run?.Session.Prompt;
        }
        if (run is null)
            return;

        var typing = model.Mode == PracticeMode.Typed;
        PracticeModePicker.SelectedIndex = typing ? 1 : 0;
        PracticeModePicker.IsVisible = run.CanChoose;
        PracticeChoices.IsVisible = !typing;
        PracticeEntry.IsVisible = typing;
        PracticeHint.Text = model.Hint;
        PracticeHint.IsVisible = !string.IsNullOrEmpty(model.Hint);
        HintButton.IsEnabled = model.CanRevealHint && !run.HasPending;
        PracticeModePicker.IsEnabled = PracticeChoices.IsEnabled = PracticeEntry.IsEnabled = !run.HasPending;
        SavePractice.IsVisible = run.HasPending;
        ReturnReading.IsEnabled = !run.HasPending;
        UpdateSubmit();

        var feedback = model.Feedback;
        SubmitPractice.Text = feedback?.Result is PracticeResult.Partial or PracticeResult.Retry
            ? "Check retry" : "Check answer";
        FeedbackPanel.IsVisible = feedback is not null;
        if (feedback is null)
            return;
        FeedbackTitle.Text = feedback.Result switch
        {
            PracticeResult.Correct => "Correct",
            PracticeResult.Partial => "Partly correct · try again",
            PracticeResult.Retry => "Try again",
            PracticeResult.ValidAlternative => "Valid alternative",
            _ => "This answer cannot be assessed",
        };
        FeedbackText.Text = feedback.Explanation;
        ExpectedAnswer.IsVisible = feedback.Expected.Count > 0;
        ExpectedAnswer.Text = string.Join(" / ", feedback.Expected);
    }

    private void UpdateSubmit()
    {
        SubmitPractice.IsEnabled = model.Practice?.HasPending == false && (model.Mode == PracticeMode.Typed
            ? !string.IsNullOrWhiteSpace(PracticeEntry.Text)
            : PracticeChoices.SelectedIndex >= 0);
    }

    private void OnPracticeModeChanged(object? sender, EventArgs args)
    {
        if (ready && !refreshing && PracticeModePicker.SelectedIndex >= 0)
            model.SetPracticeMode(PracticeModePicker.SelectedIndex == 1 ? PracticeMode.Typed : PracticeMode.Choice);
    }

    private void OnPracticeInputChanged(object? sender, EventArgs args)
    {
        if (ready)
            UpdateSubmit();
    }

    private void OnSubmitPractice(object? sender, EventArgs args)
    {
        if (!ready || !SubmitPractice.IsEnabled)
            return;
        if (model.Mode == PracticeMode.Typed)
        {
            var answer = PracticeEntry.Text;
            PracticeEntry.Text = string.Empty;
            model.SubmitTyped(answer);
        }
        else
        {
            var index = PracticeChoices.SelectedIndex;
            PracticeChoices.SelectedIndex = -1;
            model.SubmitChoice(index);
        }
    }
}

using Microsoft.Maui.Handlers;
using NativeTextDecorations = Windows.UI.Text.TextDecorations;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;

namespace NativeText;

internal sealed class PassageHandler() : ViewHandler<PassageView, RichTextBlock>(Mappings)
{
    private static readonly PropertyMapper<PassageView, PassageHandler> Mappings = new(ViewMapper)
    {
        [nameof(Passage.ActiveCue)] = (handler, view) => handler.Highlight(view.Model.ActiveCue),
        [nameof(PassageView.TextSize)] = (handler, view) => handler.PlatformView.FontSize = view.TextSize
    };

    private readonly Dictionary<Run, int> tokenRuns = [];
    private readonly Dictionary<int, List<Run>> cueRuns = [];
    private int? highlighted;

    protected override RichTextBlock CreatePlatformView() => new() { IsTextSelectionEnabled = true };

    protected override void ConnectHandler(RichTextBlock platformView)
    {
        base.ConnectHandler(platformView);
        var paragraph = new Paragraph();
        var segments = VirtualView.Model.Segments;
        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            var run = new Run { Text = segment.Text };
            paragraph.Inlines.Add(run);
            if (segment.IsWord)
                tokenRuns.Add(run, i);
            if (!cueRuns.TryGetValue(segment.Cue, out var runs))
                cueRuns.Add(segment.Cue, runs = []);
            runs.Add(run);
        }
        platformView.Blocks.Add(paragraph);
        platformView.Tapped += OnTapped;
    }

    protected override void DisconnectHandler(RichTextBlock platformView)
    {
        platformView.Tapped -= OnTapped;
        platformView.Blocks.Clear();
        tokenRuns.Clear();
        cueRuns.Clear();
        highlighted = null;
        base.DisconnectHandler(platformView);
    }

    private void OnTapped(object sender, TappedRoutedEventArgs args)
    {
        if (PlatformView.SelectedText.Length != 0)
            return;
        var position = PlatformView.GetPositionFromPoint(args.GetPosition(PlatformView));
        if (position?.Parent is Run run && tokenRuns.TryGetValue(run, out var index))
            VirtualView.Inspect(index);
    }

    private void Highlight(int? cue)
    {
        if (highlighted is int previous && cueRuns.TryGetValue(previous, out var oldRuns))
            foreach (var run in oldRuns)
                run.TextDecorations = NativeTextDecorations.None;

        if (cue is int active && cueRuns.TryGetValue(active, out var newRuns))
            foreach (var run in newRuns)
                run.TextDecorations = NativeTextDecorations.Underline;

        highlighted = cue;
    }
}

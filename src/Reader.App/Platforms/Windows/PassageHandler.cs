using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using NativeTextDecorations = global::Windows.UI.Text.TextDecorations;

namespace Reader.App;

internal sealed class PassageHandler() : ViewHandler<PassageView, RichTextBlock>(Mappings)
{
    private static readonly PropertyMapper<PassageView, PassageHandler> Mappings = new(ViewMapper)
    {
        [nameof(PassageView.ActiveCue)] = (handler, view) => handler.Highlight(view.ActiveCue),
        [nameof(PassageView.TextSize)] = (handler, view) => handler.PlatformView.FontSize = view.TextSize
    };

    private readonly Dictionary<Run, int> tokenRuns = [];

    protected override RichTextBlock CreatePlatformView() => new()
    {
        IsTextSelectionEnabled = true,
        FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Georgia"),
        Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(global::Windows.UI.Color.FromArgb(255, 36, 51, 45)),
        IsTabStop = true,
    };

    protected override void ConnectHandler(RichTextBlock platformView)
    {
        base.ConnectHandler(platformView);
        var paragraph = new Paragraph();
        var segments = VirtualView.Segments;
        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            var run = new Run { Text = segment.Text };
            paragraph.Inlines.Add(run);
            if (segment.TokenId is not null)
                tokenRuns.Add(run, index);
        }
        platformView.Blocks.Add(paragraph);
        platformView.Tapped += OnTapped;
        Highlight(VirtualView.ActiveCue);
    }

    protected override void DisconnectHandler(RichTextBlock platformView)
    {
        platformView.Tapped -= OnTapped;
        platformView.Blocks.Clear();
        tokenRuns.Clear();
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

    private void Highlight(bool active)
    {
        if (PlatformView.Blocks.Count != 0)
            PlatformView.Blocks[0].TextDecorations = active ? NativeTextDecorations.Underline : NativeTextDecorations.None;
    }
}

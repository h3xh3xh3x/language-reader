using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using Microsoft.Maui.Handlers;

namespace Reader.App;

internal sealed class PassageHandler() : ViewHandler<PassageView, TextView>(Mappings)
{
    private static readonly PropertyMapper<PassageView, PassageHandler> Mappings = new(ViewMapper)
    {
        [nameof(PassageView.ActiveCue)] = (handler, view) => handler.Highlight(view.ActiveCue),
        [nameof(PassageView.TextSize)] = (handler, view) => handler.PlatformView.TextSize = (float)view.TextSize
    };

    private ISpannable? formatted;
    private UnderlineSpan? underline;
    private float downX, downY;

    protected override TextView CreatePlatformView()
    {
        var view = new TextView(Context);
        view.SetTextIsSelectable(true);
        view.SetTextColor(global::Android.Graphics.Color.Rgb(36, 51, 45));
        view.Typeface = global::Android.Graphics.Typeface.Serif;
        view.SetLineSpacing(0, 1.15f);
        return view;
    }

    protected override void ConnectHandler(TextView platformView)
    {
        base.ConnectHandler(platformView);
        var text = string.Concat(VirtualView.Segments.Select(segment => segment.Text));
        using var buffer = new SpannableString(text);
        platformView.SetText(buffer, TextView.BufferType.Spannable);
        formatted = platformView.TextFormatted as ISpannable;
        underline = new UnderlineSpan();
        platformView.Touch += OnTouch;
        Highlight(VirtualView.ActiveCue);
    }

    protected override void DisconnectHandler(TextView platformView)
    {
        platformView.Touch -= OnTouch;
        formatted = null;
        underline?.Dispose();
        underline = null;
        base.DisconnectHandler(platformView);
    }

    private void OnTouch(object? sender, global::Android.Views.View.TouchEventArgs args)
    {
        args.Handled = false;
        var touch = args.Event;
        if (touch is null)
            return;
        var x = touch.GetX();
        var y = touch.GetY();
        if (touch.ActionMasked == MotionEventActions.Down)
        {
            downX = x;
            downY = y;
            return;
        }

        var slop = PlatformView.Context is { } context ? ViewConfiguration.Get(context)?.ScaledTouchSlop ?? 0 : 0;
        if (touch.ActionMasked != MotionEventActions.Up ||
            Math.Abs(x - downX) > slop || Math.Abs(y - downY) > slop ||
            touch.EventTime - touch.DownTime >= ViewConfiguration.LongPressTimeout ||
            PlatformView.SelectionStart != PlatformView.SelectionEnd)
            return;

        var position = PlatformView.GetOffsetForPosition(x, y);
        var segments = VirtualView.Segments;
        for (var index = 0; index < segments.Count; index++)
        {
            var segment = segments[index];
            if (position < segment.Start || position >= segment.Start + segment.Text.Length)
                continue;
            VirtualView.Inspect(index);
            return;
        }
    }

    private void Highlight(bool active)
    {
        if (formatted is null || underline is null)
            return;
        formatted.RemoveSpan(underline);
        if (active && formatted.Length() > 0)
            formatted.SetSpan(underline, 0, formatted.Length(), SpanTypes.ExclusiveExclusive);
        PlatformView.Invalidate();
    }
}

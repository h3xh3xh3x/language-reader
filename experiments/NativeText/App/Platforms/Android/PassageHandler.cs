using Android.Text;
using Android.Text.Style;
using Android.Views;
using Android.Widget;
using Microsoft.Maui.Handlers;

namespace NativeText;

internal sealed class PassageHandler() : ViewHandler<PassageView, TextView>(Mappings)
{
    private static readonly PropertyMapper<PassageView, PassageHandler> Mappings = new(ViewMapper)
    {
        [nameof(Passage.ActiveCue)] = (handler, view) => handler.Highlight(view.Model.ActiveCue),
        [nameof(PassageView.TextSize)] = (handler, view) => handler.PlatformView.TextSize = (float)view.TextSize
    };

    private ISpannable? formatted;
    private readonly UnderlineSpan underline = new();
    private float downX, downY;

    protected override TextView CreatePlatformView()
    {
        var nativeView = new TextView(Context);
        nativeView.SetTextIsSelectable(true);
        return nativeView;
    }

    protected override void ConnectHandler(TextView platformView)
    {
        base.ConnectHandler(platformView);
        var text = string.Concat(VirtualView.Model.Segments.Select(segment => segment.Text));
        platformView.SetText(new SpannableString(text), TextView.BufferType.Spannable);
        formatted = platformView.TextFormatted as ISpannable;
        platformView.Touch += OnTouch;
    }

    protected override void DisconnectHandler(TextView platformView)
    {
        platformView.Touch -= OnTouch;
        formatted = null;
        base.DisconnectHandler(platformView);
    }

    private void OnTouch(object? sender, Android.Views.View.TouchEventArgs args)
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

        var slop = PlatformView.Context is { } context
            ? ViewConfiguration.Get(context)?.ScaledTouchSlop ?? 0
            : 0;
        if (touch.ActionMasked != MotionEventActions.Up ||
            Math.Abs(x - downX) > slop || Math.Abs(y - downY) > slop ||
            touch.EventTime - touch.DownTime >= ViewConfiguration.LongPressTimeout ||
            PlatformView.SelectionStart != PlatformView.SelectionEnd)
            return;

        var position = PlatformView.GetOffsetForPosition(x, y);
        var segments = VirtualView.Model.Segments;
        for (var i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            if (position >= segment.Start && position < segment.Start + segment.Text.Length)
            {
                VirtualView.Inspect(i);
                return;
            }
        }
    }

    private void Highlight(int? cue)
    {
        if (formatted is null)
            return;
        formatted.RemoveSpan(underline);
        if (cue is int active)
        {
            var segments = VirtualView.Model.Segments.Where(segment => segment.Cue == active).ToArray();
            if (segments.Length > 0)
                formatted.SetSpan(underline, segments[0].Start,
                    segments[^1].Start + segments[^1].Text.Length, SpanTypes.ExclusiveExclusive);
        }
        PlatformView.Invalidate();
    }
}

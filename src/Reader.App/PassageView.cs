using Reader.Application;
using Reader.Domain;

namespace Reader.App;

internal sealed class PassageView(Sentence sentence) : View
{
    public IReadOnlyList<TextSegment> Segments { get; } = PassageText.Split(sentence);
    public double TextSize { get; private set; } = 26;
    public bool ActiveCue { get; private set; }
    public event Action<string>? Inspected;

    public void SetCue(bool active)
    {
        if (ActiveCue == active)
            return;
        ActiveCue = active;
        Handler?.UpdateValue(nameof(ActiveCue));
    }

    public void Inspect(int index)
    {
        if (Segments[index].TokenId is { } token)
            Inspected?.Invoke(token);
    }

    public void SetSize(double size)
    {
        TextSize = size;
        Handler?.UpdateValue(nameof(TextSize));
    }
}

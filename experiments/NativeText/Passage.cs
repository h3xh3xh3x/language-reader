using System.Text.RegularExpressions;

namespace NativeText;

internal sealed class Passage
{
    private static readonly Regex Parts = new(@"\p{L}[\p{L}\p{M}]*(?:[’'][\p{L}\p{M}]+)*|[^\p{L}]+");

    public IReadOnlyList<Segment> Segments { get; }
    public int? Selected { get; private set; }
    public int Position { get; private set; }
    public int? ActiveCue => Position < 3000 ? Position / 1500 : null;

    public Passage(string text)
    {
        var firstSentenceEnd = text.IndexOf('!') + 1;
        Segments = Parts.Matches(text).Select(match => new Segment(
            match.Index, match.Value, char.IsLetter(match.Value[0]),
            match.Index < firstSentenceEnd ? 0 : 1)).ToArray();
    }

    public void Seek(int milliseconds) => Position = Math.Clamp(milliseconds, 0, 3000);

    public void Inspect(int segmentIndex)
    {
        if (Segments[segmentIndex].IsWord)
            Selected = segmentIndex;
    }
}

internal sealed record Segment(int Start, string Text, bool IsWord, int Cue);

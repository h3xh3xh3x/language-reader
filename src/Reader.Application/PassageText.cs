using System.Text;
using Reader.Domain;

namespace Reader.Application;

public sealed record TextSegment(int Start, string Text, string? TokenId);

public static class PassageText
{
    public static IReadOnlyList<TextSegment> Split(Sentence sentence)
    {
        var offsets = new List<int> { 0 };
        foreach (var rune in sentence.Text.EnumerateRunes())
            offsets.Add(offsets[^1] + rune.Utf16SequenceLength);

        var parts = new List<TextSegment>();
        var cursor = 0;
        foreach (var token in sentence.Tokens)
        {
            var start = offsets[token.Start];
            var end = offsets[token.End];
            Add(cursor, start, null);
            Add(start, end, token.Id);
            cursor = end;
        }
        Add(cursor, sentence.Text.Length, null);
        return parts;

        void Add(int start, int end, string? tokenId)
        {
            if (end > start)
                parts.Add(new TextSegment(start, sentence.Text[start..end], tokenId));
        }
    }
}

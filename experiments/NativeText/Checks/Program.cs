using NativeText;

const string text = "Оле́на, Оле́на! Librum dat.";
var passage = new Passage(text);
Check(string.Concat(passage.Segments.Select(segment => segment.Text)) == text, "Lossless text");
Check(passage.Segments[0].Text == "Оле́на" && passage.Segments[0].IsWord, "Combining mark");
Check(passage.Segments[2].Text == passage.Segments[0].Text, "Repeated words");
Check(passage.Segments[2].Start == 8, "Distinct UTF-16 position");
Check(!passage.Segments[1].IsWord, "Punctuation excluded from inspection");

passage.Seek(1499);
passage.Inspect(2);
Check(passage.Selected == 2 && passage.ActiveCue == 0 && passage.Position == 1499,
    "Inspection leaves clock and cue intact");
passage.Seek(1500);
Check(passage.Selected == 2 && passage.ActiveCue == 1, "Half-open cue boundary");
passage.Inspect(1);
Check(passage.Selected == 2, "Punctuation preserves selection");
passage.Seek(3000);
Check(passage.ActiveCue == null, "Highlight ends with clock");
Console.WriteLine("8 native text behavior checks passed.");

static void Check(bool passed, string name)
{
    if (!passed)
        throw new InvalidOperationException(name);
}

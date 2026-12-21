using System.Diagnostics;

namespace NativeText;

internal sealed class ReaderPage : ContentPage
{
    private readonly PassageView passage = new(ReadSample());
    private readonly Label clock = new();
    private readonly Label word = new() { Text = "Select a word to inspect it." };
    private readonly Stopwatch playback = new();
    private readonly IDispatcherTimer timer;

    public ReaderPage()
    {
        Title = "Native text experiment";
        timer = Dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(30);
        timer.Tick += (_, _) => UpdateClock();
        passage.Inspected += () =>
        {
            var token = passage.Model.Segments[passage.Model.Selected!.Value];
            word.Text = $"Selected: {token.Text} (position {token.Start + 1})";
        };

        var play = new Button { Text = "Play simulated clock" };
        play.Clicked += (_, _) =>
        {
            playback.Restart();
            UpdateClock();
            timer.Start();
        };
        var nextWord = new Button { Text = "Inspect next word" };
        nextWord.Clicked += (_, _) =>
        {
            var segments = passage.Model.Segments;
            var next = Enumerable.Range(0, segments.Count)
                .Where(index => segments[index].IsWord)
                .OrderBy(index => index <= (passage.Model.Selected ?? -1)).First();
            passage.Inspect(next);
        };
        var size = new Slider(20, 40, 20);
        SemanticProperties.SetDescription(size, "Text size");
        size.ValueChanged += (_, args) => passage.SetSize(args.NewValue);
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 24,
                Spacing = 12,
                Children = { passage, word, nextWord, play, clock, new Label { Text = "Text size" }, size }
            }
        };
        UpdateClock();
    }

    private static string ReadSample()
    {
        using var stream = typeof(ReaderPage).Assembly.GetManifestResourceStream("NativeText.Sample.txt")
            ?? throw new InvalidOperationException("The embedded passage fixture is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private void UpdateClock()
    {
        passage.Seek((int)playback.ElapsedMilliseconds);
        clock.Text = $"Simulated clock · {passage.Model.Position / 1000.0:F2} s";
        if (passage.Model.ActiveCue == null)
        {
            playback.Stop();
            timer.Stop();
        }
    }
}

internal sealed class PassageView(string text) : View
{
    public Passage Model { get; } = new(text);
    public double TextSize { get; private set; } = 20;
    public event Action? Inspected;

    public void Seek(int milliseconds)
    {
        var previous = Model.ActiveCue;
        Model.Seek(milliseconds);
        if (Model.ActiveCue != previous)
            Handler?.UpdateValue(nameof(Passage.ActiveCue));
    }

    public void Inspect(int index)
    {
        Model.Inspect(index);
        if (Model.Selected == index)
            Inspected?.Invoke();
    }

    public void SetSize(double size)
    {
        TextSize = size;
        Handler?.UpdateValue(nameof(TextSize));
    }
}

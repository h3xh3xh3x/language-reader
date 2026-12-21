using Reader.Application;
using Reader.Domain;

namespace Reader.App;

public partial class ReaderPage : ContentPage
{
    private static readonly double[] Speeds = [0.75, 0.9, 1, 1.15, 1.25];
    private readonly ReaderViewModel model;
    private readonly IDispatcherTimer clock;
    private readonly Dictionary<string, PassageView> paragraphs = [];
    private ReaderSession? displayedSession;
    private string? displayedVariant;
    private string? displayedScene;
    private string? displayedComparison;
    private Sentence[] scenes = [];
    private bool refreshing;
    private bool dragging;
    private bool resetScroll;

    internal ReaderPage(ReaderViewModel model)
    {
        this.model = model;
        InitializeComponent();
        BindingContext = model;
        Speed.ItemsSource = Speeds.Select(speed => $"{speed:0.##}×").ToArray();
        Speed.SelectedIndex = 2;

        clock = Dispatcher.CreateTimer();
        clock.Interval = TimeSpan.FromMilliseconds(50);
        clock.Tick += (_, _) => model.Tick();
        Loaded += (_, _) => clock.Start();
        Unloaded += (_, _) => clock.Stop();
        model.PropertyChanged += (_, _) => Refresh();
        Refresh();
    }

    private void Refresh()
    {
        refreshing = true;
        try
        {
            Status.Text = model.Busy ? "Opening book…" : model.Error;
            Status.IsVisible = !string.IsNullOrEmpty(Status.Text);
            var session = model.Session;
            Welcome.IsVisible = session is null;
            Reader.IsVisible = Player.IsVisible = session is not null;
            if (session is null)
                return;

            var book = session.Book;
            if (displayedSession != session || displayedVariant != session.Variant)
            {
                displayedSession = session;
                displayedVariant = session.Variant;
                displayedScene = null;
                displayedComparison = null;
                scenes = session.Sentences.DistinctBy(line => line.Scene).ToArray();
                ScenePicker.ItemsSource = scenes.Select(line => SceneName(line.Scene)).ToArray();
                BookTitle.Text = book.Title;
                Edition.Text = $"{LanguageName(book.Language)} · {SceneName(book.EditionId)}";
                Version.Text = VariantName(session.Variant);
                VersionButton.Text = session.Variant == "base" ? "Read past version" : "Read original";
            }

            if (displayedScene != session.Scene)
            {
                displayedScene = session.Scene;
                ScenePicker.SelectedIndex = Array.FindIndex(scenes, line => line.Scene == session.Scene);
                RenderPassage(Passage, session.Passage, selectable: true);
                resetScroll = true;
                _ = ScrollToTopAsync();
            }
            foreach (var (sentence, view) in paragraphs)
                view.SetCue(sentence == session.ActiveCue);

            UpdateComparison(session);
            VersionButton.IsEnabled = session.Comparison().Count > 0;
            UpdateInspector(session.Inspection);

            var track = session.Track;
            Voice.Text = track?.Voice ?? "Narration unavailable for this version";
            Clock.Text = track is null ? "" : $"{FormatTime(session.PositionMs)} / {FormatTime(track.DurationMs)}";
            Scrubber.IsVisible = track is not null;
            Scrubber.Maximum = Math.Max(1, track?.DurationMs ?? 0);
            if (!dragging)
                Scrubber.Value = session.PositionMs;
            Play.Text = session.IsPlaying ? "Pause" : "Play";
            Play.IsEnabled = Scrubber.IsEnabled = Replay.IsEnabled = Speed.IsEnabled = model.CanPlay;
            Follow.Text = session.Follow ? "Following" : "Follow audio";
        }
        finally
        {
            refreshing = false;
        }
    }

    private async Task ScrollToTopAsync()
    {
        try { await ReadingScroll.ScrollToAsync(0, 0, animated: false); }
        finally { resetScroll = false; }
    }

    private void UpdateComparison(ReaderSession session)
    {
        Comparison.IsVisible = model.ShowComparison;
        CompareButton.Text = model.ShowComparison ? "Hide comparison" : "Compare";
        var key = session.SentenceId;
        if (!model.ShowComparison || key == displayedComparison)
            return;
        displayedComparison = key;
        var aligned = session.Comparison();
        ComparisonHeading.Text = VariantName(session.Variant == "base" ? "past" : "base");
        RenderPassage(ComparisonPassage, aligned, selectable: false);
        if (aligned.Count == 0)
            ComparisonPassage.Children.Add(new Label { Text = "This scene has no aligned passage." });
    }

    private void UpdateInspector(WordInspection? word)
    {
        Inspector.IsVisible = word is not null;
        if (word is null)
            return;
        Surface.Text = word.Surface;
        Gloss.Text = $"{word.Lemma} · {word.Gloss}";
        var details = word.Features.Select(pair => $"{pair.Key} {pair.Value}").ToList();
        if (word.GoverningWord is { } head)
            details.Add($"{word.Relation} → {head}");
        Grammar.Text = string.Join(" · ", details);
        Grammar.IsVisible = details.Count > 0;
        Explanation.Text = word.Explanation;
        Paradigm.Text = word.Paradigm;
        Paradigm.IsVisible = !string.IsNullOrEmpty(word.Paradigm);
    }

    private void RenderPassage(VerticalStackLayout layout, IReadOnlyList<Sentence> sentences, bool selectable)
    {
        layout.Children.Clear();
        if (selectable)
            paragraphs.Clear();
        foreach (var sentence in sentences)
        {
            var view = new PassageView(sentence);
            view.SetSize(ReadingSize.Value);
            if (selectable)
            {
                view.Inspected += token => model.Inspect(sentence.Id, token);
                paragraphs.Add(sentence.Id, view);
            }
            layout.Children.Add(view);
        }
    }

    private void OnScrolled(object? sender, ScrolledEventArgs args)
    {
        if (!resetScroll && !refreshing && args.ScrollY > 1)
            model.ManualScroll();
    }

    private void OnSceneChanged(object? sender, EventArgs args)
    {
        if (!refreshing && ScenePicker.SelectedIndex >= 0)
            model.Navigate(scenes[ScenePicker.SelectedIndex].Id);
    }

    private void OnSeekValue(object? sender, ValueChangedEventArgs args)
    {
        if (!refreshing && !dragging)
            model.Seek((int)args.NewValue);
    }

    private void OnSeekStart(object? sender, EventArgs args) => dragging = true;

    private void OnSeekEnd(object? sender, EventArgs args)
    {
        dragging = false;
        model.Seek((int)Scrubber.Value);
    }

    private void OnSpeedChanged(object? sender, EventArgs args)
    {
        if (Speed.SelectedIndex >= 0)
            model.SetSpeed(Speeds[Speed.SelectedIndex]);
    }

    private void OnSizeChanged(object? sender, ValueChangedEventArgs args)
    {
        foreach (var view in paragraphs.Values)
            view.SetSize(args.NewValue);
        foreach (var view in ComparisonPassage.Children.OfType<PassageView>())
            view.SetSize(args.NewValue);
    }

    private static string FormatTime(int milliseconds) => TimeSpan.FromMilliseconds(milliseconds).ToString(@"m\:ss");
    private static string VariantName(string variant) => variant == "base" ? "Original version" : "Past-tense variant";
    private static string SceneName(string scene) => scene.Length == 0
        ? scene : char.ToUpperInvariant(scene[0]) + scene[1..].Replace('-', ' ');
    private static string LanguageName(string language) => language switch
    {
        "uk" => "Ukrainian",
        "la" => "Latin",
        _ => language,
    };
}

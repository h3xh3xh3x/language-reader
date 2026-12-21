using System.ComponentModel;
using System.Windows.Input;
using Reader.Application;
using Reader.Domain;
using Reader.Packages;

namespace Reader.App;

internal sealed partial class ReaderViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ReadpackStore store;
    private readonly Func<IProfileStore> openProfile;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Dictionary<(string Work, string Edition, int Revision), ReaderResume> sessions = [];
    private IAudioTransport? audio;
    private string? audioPath;
    private int generation;
    private bool disposed;
    private bool initialized;
    private IProfileStore? profile;
    private bool followAudio = true;
    private ReadingPositionWriter? positionWriter;
    internal static readonly double[] PlaybackSpeeds = [0.75, 0.9, 1, 1.15, 1.25];
    internal const double DefaultTextSize = 26;
    internal const double MinimumTextSize = 18;
    internal const double MaximumTextSize = 52;

    public ReaderViewModel(ReadpackStore store, Func<IProfileStore> openProfile)
    {
        this.store = store;
        this.openProfile = openProfile;
        InitializePracticeCommands();
        OpenUkrainian = new Command(async () => await OpenDemoAsync("uk"));
        OpenLatin = new Command(async () => await OpenDemoAsync("la"));
        Import = new Command(async () => await ImportAsync());
        TogglePlayback = new Command(TogglePlay);
        Replay = new Command(() => RunAudio(() =>
        {
            if (Session?.Replay() is not int start || audio is null)
                return;
            audio.Seek(start);
            audio.Play(Speed);
            Tick();
            Remember(explicitNavigation: true);
        }));
        ToggleFollow = new Command(() =>
        {
            if (Session is null)
                return;
            Session.SetFollow(!Session.Follow);
            followAudio = Session.Follow;
            SaveSettings();
            Remember();
            Change();
        });
        ToggleComparison = new Command(() =>
        {
            ShowComparison = !ShowComparison;
            Change();
        });
        ChangeVersion = new Command(() => RunAudio(() =>
        {
            if (Session is null)
                return;
            var before = Session.Variant;
            audio?.Pause();
            if (Session.SwitchVariant() is int target)
                audio?.Seek(target);
            Remember(explicitNavigation: before != Session.Variant);
            Change();
        }));
        CloseInspector = new Command(() =>
        {
            Session?.ClearSelection();
            Change();
        });
        InspectNext = new Command(() =>
        {
            if (Session is null)
                return;
            var words = Session.Passage.SelectMany(line => line.Tokens.Select(token =>
                new WordSelection(line.Id, token.Id))).ToArray();
            if (words.Length == 0)
                return;
            var snapshot = Session.Capture();
            var current = Session.Variant == "base" ? snapshot.BaseSelection : snapshot.PastSelection;
            var next = words[(Array.IndexOf(words, current) + 1) % words.Length];
            Inspect(next.SentenceId, next.TokenId);
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ReaderSession? Session { get; private set; }
    public bool Busy { get; private set; }
    public bool CanOpen => initialized && !Busy && Practice is null;
    public bool CanPlay => !Busy && Practice is null && audio is not null && Session?.Track is not null;
    public bool ShowComparison { get; private set; }
    public string? Error { get; private set; }
    public double Speed { get; private set; } = 1;
    public double TextScale { get; private set; } = 1;
    public IReadOnlyList<LibraryBook> Library { get; private set; } = [];
    public ICommand OpenUkrainian { get; }
    public ICommand OpenLatin { get; }
    public ICommand Import { get; }
    public ICommand TogglePlayback { get; }
    public ICommand Replay { get; }
    public ICommand ToggleFollow { get; }
    public ICommand ToggleComparison { get; }
    public ICommand ChangeVersion { get; }
    public ICommand CloseInspector { get; }
    public ICommand InspectNext { get; }

    public async Task InitializeAsync()
    {
        if (initialized || Busy || disposed)
            return;
        Busy = true;
        Change();
        ReadingPosition? latest = null;
        try
        {
            profile = openProfile();
            var settings = profile.GetSettings();
            Speed = PlaybackSpeeds.MinBy(speed => Math.Abs(speed - settings.PlaybackSpeed));
            TextScale = Math.Clamp(settings.TextScale, MinimumTextSize / DefaultTextSize, MaximumTextSize / DefaultTextSize);
            followAudio = settings.FollowAudio;
            latest = profile.GetPosition();
            var positions = profile.ListPositions();
            var library = await Task.Run(() => ReadLibrary(positions));
            if (disposed)
                return;
            Library = library;
        }
        catch (Exception error)
        {
            Error = $"Could not load the reader profile. {error.Message}";
        }
        finally
        {
            initialized = true;
            Busy = false;
            if (!disposed)
                Change();
        }
        if (!disposed && latest is not null)
            await OpenLibraryAsync(latest.Bookmark.WorkId, latest.Bookmark.EditionId);
    }

    public Task OpenLibraryAsync(string workId, string editionId) => OpenAsync(() =>
        Task.Run<BookRevision?>(() => store.Open(workId, editionId)
            ?? throw new IOException("This installed edition is unavailable.")));

    public void SetTextScale(double scale, bool persist)
    {
        if (TextScale == scale)
            return;
        TextScale = scale;
        if (persist)
            SaveSettings();
    }

    public void CommitTextScale() => SaveSettings();

    public void Inspect(string sentenceId, string tokenId)
    {
        Session?.Inspect(sentenceId, tokenId);
        Change();
    }

    public void Navigate(string sentenceId) => RunAudio(() =>
    {
        if (Session is null)
            return;
        if (Session.GoTo(sentenceId) is int start)
            audio?.Seek(start);
        Tick();
        Remember(explicitNavigation: true);
        Change();
    });

    public void ManualScroll()
    {
        if (Practice is not null || Session?.Follow != true)
            return;
        Session.SetFollow(false);
        followAudio = false;
        SaveSettings();
        Change();
    }

    public void Seek(int positionMs) => RunAudio(() =>
    {
        if (!CanPlay)
            return;
        audio!.Seek(positionMs);
        Tick();
        Remember(explicitNavigation: true);
    });

    public void SetSpeed(double speed) => RunAudio(() =>
    {
        if (Speed == speed)
            return;
        Speed = speed;
        SaveSettings();
        if (CanPlay && audio!.Playing)
            audio.Play(Speed);
        Tick();
    });

    public void Tick() => RunAudio(() =>
    {
        if (Practice is not null || audio is null || Session?.Track is not { } track)
            return;
        if (audio.Failure is { } failure)
            throw new IOException(failure);
        var position = audio.Ended ? track.DurationMs : audio.PositionMs;
        if (Session.PositionMs == position && Session.IsPlaying == audio.Playing)
            return;
        var previous = Session.SentenceId;
        Session.UpdatePlayback(audio.Generation, position, audio.Playing);
        if (previous != Session.SentenceId || !Session.IsPlaying && audio.Ended)
            Remember();
        Change();
    });

    public void Suspend() => RunAudio(() =>
    {
        audio?.Pause();
        Tick();
        Remember();
        SaveSettings();
        RetryPracticeSave();
    });

    public void Dispose()
    {
        if (disposed)
            return;
        Suspend();
        disposed = true;
        lifetime.Cancel();
        CloseAudio();
        lifetime.Dispose();
    }

    private void TogglePlay() => RunAudio(() =>
    {
        if (!CanPlay)
            return;
        if (audio!.Playing)
        {
            audio.Pause();
            Tick();
            Remember();
            return;
        }
        if (audio.Ended || Session!.PositionMs >= Session.Track!.DurationMs)
            audio.Seek(0);
        audio.Play(Speed);
        Tick();
    });

    private Task OpenDemoAsync(string language) => OpenAsync(async () =>
    {
        var installed = await Task.Run(() => store.Open("book-handover-" + language, "course-original"));
        if (installed is not null)
            return installed;
        await using var sample = await FileSystem.OpenAppPackageFileAsync(language + "-narrated.readpack");
        return await Task.Run(() => store.Install(sample));
    });

    private Task ImportAsync() => OpenAsync(async () =>
    {
        var selected = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Import a .readpack book" });
        if (selected is null)
            return null;
        await using var input = await selected.OpenReadAsync();
        return await Task.Run(() => store.Install(input));
    });

    private async Task OpenAsync(Func<Task<BookRevision?>> open)
    {
        if (!CanOpen || disposed)
            return;
        Busy = true;
        Error = null;
        Change();
        var cancellation = lifetime.Token;
        var hasSwitchedBook = false;

        try
        {
            var book = await open();
            if (book is null || disposed)
                return;
            Suspend();
            CloseAudio();
            var key = (book.WorkId, book.EditionId, book.Revision);
            var saved = ReadPosition(book, out var readFailed);
            var diskResume = ReaderResume.FromPosition(book, saved, followAudio, store, out var unresolved);
            var resume = sessions.GetValueOrDefault(key) ?? diskResume;
            Session = new ReaderSession(book, ++generation, resume with { Follow = followAudio });
            positionWriter = new ReadingPositionWriter(profile, unresolved, readFailed);
            if (unresolved)
                Error = "This revision has no match for your saved sentence. Choose a scene to update the bookmark.";
            hasSwitchedBook = true;
            ShowComparison = false;
            AddToLibrary(book);
            Remember();

            if (book.Audio is not null)
            {
                audioPath = Path.Combine(FileSystem.CacheDirectory, $"narration-{Guid.NewGuid():N}.wav");
                await StageAudioAsync(book, audioPath, cancellation);
                cancellation.ThrowIfCancellationRequested();
                audio = await NativeAudio.OpenAsync(audioPath, generation, cancellation);
                if (disposed)
                {
                    CloseAudio();
                    return;
                }
                audio.Seek(Session.PositionMs);
            }
        }
        catch (Exception error)
        {
            if (!disposed)
                Error = error.Message;
            if (hasSwitchedBook)
                CloseAudio();
        }
        finally
        {
            Busy = false;
            if (!disposed)
                Change();
        }
    }

    private async Task StageAudioAsync(BookRevision book, string path, CancellationToken cancellation)
    {
        try
        {
            using var input = await Task.Run(() => store.OpenAudio(book), cancellation)
                ?? throw new IOException("The installed recording is unavailable.");
            cancellation.ThrowIfCancellationRequested();
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await input.CopyToAsync(output, cancellation);
        }
        catch
        {
            DeleteAudioFile(path);
            throw;
        }
    }

    private void Remember(bool explicitNavigation = false)
    {
        if (Session is { Book: var book } session)
        {
            sessions[(book.WorkId, book.EditionId, book.Revision)] = session.Capture();
            if (positionWriter is not { } writer)
                return;
            SaveProfile(() =>
            {
                var unresolved = writer.UnresolvedBookmark;
                writer.Save(session.ReadingPosition, explicitNavigation);
                if (unresolved && !writer.UnresolvedBookmark)
                    Error = null;
            });
        }
    }

    private ReadingPosition? ReadPosition(BookRevision book, out bool readFailed)
    {
        readFailed = false;
        try { return profile?.GetPosition(book.WorkId, book.EditionId); }
        catch (Exception error)
        {
            readFailed = true;
            Error = $"Could not load the saved reading position. {error.Message}";
            return null;
        }
    }

    private void SaveSettings() => SaveProfile(() =>
        profile?.SaveSettings(new ReaderSettings(TextScale, Speed, followAudio)));

    private void SaveProfile(Action save)
    {
        try { save(); }
        catch (Exception error)
        {
            Error = $"Could not save the reader profile. {error.Message}";
            Change();
        }
    }

    private List<LibraryBook> ReadLibrary(IReadOnlyList<ReadingPosition> positions)
    {
        var catalog = new List<LibraryBook>();
        foreach (var position in positions)
        {
            var bookmark = position.Bookmark;
            var title = bookmark.WorkId;
            try { title = store.Open(bookmark.WorkId, bookmark.EditionId)?.Title ?? title; }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException) { }
            catalog.Add(new LibraryBook(bookmark.WorkId, bookmark.EditionId, title));
        }
        return catalog;
    }

    private void AddToLibrary(BookRevision book)
    {
        var edition = new LibraryBook(book.WorkId, book.EditionId, book.Title);
        if (Library.Contains(edition))
            return;
        Library = Library.Where(item => item.WorkId != book.WorkId || item.EditionId != book.EditionId)
            .Append(edition).ToArray();
    }

    private void RunAudio(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            Error = error.Message;
            CloseAudio();
            if (Session is { } session)
                session.UpdatePlayback(session.Generation, session.PositionMs, false);
            Change();
        }
    }

    private void CloseAudio()
    {
        audio?.Dispose();
        audio = null;
        if (audioPath is { } path)
            DeleteAudioFile(path);
        audioPath = null;
    }

    private static void DeleteAudioFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private void Change() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}

internal sealed record LibraryBook(string WorkId, string EditionId, string Title)
{
    public string DisplayTitle => $"{Title} · {EditionId.Replace('-', ' ')}";
}

using System.ComponentModel;
using System.Windows.Input;
using Reader.Application;
using Reader.Domain;
using Reader.Packages;

namespace Reader.App;

internal sealed class ReaderViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly ReadpackStore store;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Dictionary<(string Work, string Edition, int Revision), ReaderResume> sessions = [];
    private IAudioTransport? audio;
    private string? audioPath;
    private int generation;
    private bool disposed;

    public ReaderViewModel(ReadpackStore store)
    {
        this.store = store;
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
        }));
        ToggleFollow = new Command(() =>
        {
            if (Session is null)
                return;
            Session.SetFollow(!Session.Follow);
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
            audio?.Pause();
            if (Session.SwitchVariant() is int target)
                audio?.Seek(target);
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
    public bool CanOpen => !Busy;
    public bool CanPlay => !Busy && audio is not null && Session?.Track is not null;
    public bool ShowComparison { get; private set; }
    public string? Error { get; private set; }
    public double Speed { get; private set; } = 1;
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
        Change();
    });

    public void ManualScroll()
    {
        if (Session?.Follow != true)
            return;
        Session.SetFollow(false);
        Change();
    }

    public void Seek(int positionMs) => RunAudio(() =>
    {
        if (!CanPlay)
            return;
        audio!.Seek(positionMs);
        Tick();
    });

    public void SetSpeed(double speed) => RunAudio(() =>
    {
        Speed = speed;
        if (CanPlay && audio!.Playing)
            audio.Play(Speed);
        Tick();
    });

    public void Tick() => RunAudio(() =>
    {
        if (audio is null || Session?.Track is not { } track)
            return;
        if (audio.Failure is { } failure)
            throw new IOException(failure);
        var position = audio.Ended ? track.DurationMs : audio.PositionMs;
        if (Session.PositionMs == position && Session.IsPlaying == audio.Playing)
            return;
        Session.UpdatePlayback(audio.Generation, position, audio.Playing);
        Change();
    });

    public void Suspend() => RunAudio(() =>
    {
        audio?.Pause();
        Tick();
        Remember();
    });

    public void Dispose()
    {
        if (disposed)
            return;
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
            audio.Pause();
        else
        {
            if (audio.Ended || Session!.PositionMs >= Session.Track!.DurationMs)
                audio.Seek(0);
            audio.Play(Speed);
        }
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
        if (Busy || disposed)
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
            Session = new ReaderSession(book, ++generation, sessions.GetValueOrDefault(key));
            hasSwitchedBook = true;
            ShowComparison = false;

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

    private void Remember()
    {
        if (Session is { Book: var book } session)
            sessions[(book.WorkId, book.EditionId, book.Revision)] = session.Capture();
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

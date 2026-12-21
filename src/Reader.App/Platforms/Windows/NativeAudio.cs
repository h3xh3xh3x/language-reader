using Reader.Application;
using global::Windows.Media.Core;
using global::Windows.Media.Playback;
using global::Windows.Storage;

namespace Reader.App;

internal sealed class NativeAudio(int generation) : IAudioTransport
{
    private readonly MediaPlayer player = new() { AutoPlay = false, AudioCategory = MediaPlayerAudioCategory.Speech };
    private bool ended;
    private int playbackRevision;
    private volatile string? failure;
    private int? seekTarget;
    private int? queuedSeek;
    private double? playAfterSeek;
    private bool disposed;

    public int Generation { get; } = generation;
    public int PositionMs => queuedSeek ?? seekTarget ?? (int)player.PlaybackSession.Position.TotalMilliseconds;
    public bool Playing => playAfterSeek is not null || player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;
    public bool Ended => ended && seekTarget is null && !Playing;
    public string? Failure => failure;

    public static async Task<NativeAudio> OpenAsync(string path, int generation, CancellationToken cancellation)
    {
        var audio = new NativeAudio(generation);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            audio.player.MediaOpened += (_, _) => ready.TrySetResult();
            audio.player.MediaEnded += (_, _) =>
            {
                var revision = Volatile.Read(ref audio.playbackRevision);
                MainThread.BeginInvokeOnMainThread(() => audio.CompletePlayback(revision));
            };
            audio.player.PlaybackSession.SeekCompleted += (_, _) => MainThread.BeginInvokeOnMainThread(audio.CompleteSeek);
            audio.player.MediaFailed += (_, args) =>
            {
                audio.failure = args.ErrorMessage;
                ready.TrySetException(new IOException(args.ErrorMessage));
            };
            var file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation);
            audio.player.Source = MediaSource.CreateFromStorageFile(file);
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellation);
            return audio;
        }
        catch
        {
            audio.Dispose();
            throw;
        }
    }

    public void Play(double speed)
    {
        if (seekTarget is not null)
        {
            playAfterSeek = speed;
            return;
        }

        ended = false;
        Interlocked.Increment(ref playbackRevision);
        player.PlaybackSession.PlaybackRate = speed;
        player.Play();
    }

    public void Pause()
    {
        playAfterSeek = null;
        player.Pause();
    }

    public void Seek(int positionMs)
    {
        ended = false;
        Interlocked.Increment(ref playbackRevision);
        if (seekTarget is not null)
        {
            queuedSeek = positionMs;
            return;
        }
        if (PositionMs == positionMs)
            return;
        seekTarget = positionMs;
        player.PlaybackSession.Position = TimeSpan.FromMilliseconds(positionMs);
    }

    private void CompletePlayback(int revision)
    {
        if (disposed || revision != playbackRevision || seekTarget is not null)
            return;
        var session = player.PlaybackSession;
        ended = session.NaturalDuration > TimeSpan.Zero &&
            session.Position >= session.NaturalDuration - TimeSpan.FromMilliseconds(50);
    }

    private void CompleteSeek()
    {
        if (disposed)
            return;
        ended = false;
        seekTarget = null;
        try
        {
            if (queuedSeek is int next)
            {
                queuedSeek = null;
                Seek(next);
            }
            if (seekTarget is null && playAfterSeek is double speed)
            {
                playAfterSeek = null;
                Play(speed);
            }
        }
        catch (Exception error)
        {
            failure = error.Message;
        }
    }

    public void Dispose()
    {
        disposed = true;
        var source = player.Source as MediaSource;
        player.Dispose();
        source?.Dispose();
    }
}

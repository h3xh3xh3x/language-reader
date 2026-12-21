using Android.Media;
using Reader.Application;

namespace Reader.App;

internal sealed class NativeAudio(int generation) : IAudioTransport
{
    private readonly MediaPlayer player = new();
    private bool seekInFlight;
    private int? seekTarget;
    private int? queuedSeek;
    private double? playAfterSeek;

    public int Generation { get; } = generation;
    public int PositionMs => queuedSeek ?? seekTarget ?? player.CurrentPosition;
    public bool Playing => playAfterSeek is not null || player.IsPlaying;
    public bool Ended { get; private set; }
    public string? Failure { get; private set; }

    public static async Task<NativeAudio> OpenAsync(string path, int generation, CancellationToken cancellation)
    {
        var audio = new NativeAudio(generation);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            audio.player.Prepared += (_, _) => ready.TrySetResult();
            audio.player.SeekComplete += (_, _) => audio.CompleteSeek();
            audio.player.Completion += (_, _) => audio.Ended = !audio.seekInFlight &&
                !audio.Playing && audio.player.CurrentPosition >= audio.player.Duration - 50;
            audio.player.Error += (_, args) =>
            {
                args.Handled = true;
                audio.Failure = $"Android media error ({args.What}, {args.Extra}).";
                ready.TrySetException(new IOException(audio.Failure));
            };
            using (var attributes = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Media)!
                       .SetContentType(AudioContentType.Speech)!.Build())
                audio.player.SetAudioAttributes(attributes);
            audio.player.SetDataSource(path);
            audio.player.PrepareAsync();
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
        if (seekInFlight)
        {
            playAfterSeek = speed;
            return;
        }

        // Android applies playback parameters to a prepared player and starts it.
        using var parameters = new PlaybackParams();
        parameters.SetSpeed((float)speed);
        parameters.SetPitch(1);
        player.PlaybackParams = parameters;
        player.Start();
    }

    public void Pause()
    {
        playAfterSeek = null;
        if (player.IsPlaying)
            player.Pause();
    }

    public void Seek(int positionMs)
    {
        Ended = false;
        if (seekInFlight)
        {
            queuedSeek = positionMs;
            return;
        }
        seekTarget = positionMs;
        seekInFlight = true;
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
            player.SeekTo(positionMs, MediaPlayerSeekMode.Closest);
        else
            player.SeekTo(positionMs);
    }

    private void CompleteSeek()
    {
        seekTarget = null;
        seekInFlight = false;
        if (queuedSeek is int next)
        {
            queuedSeek = null;
            Seek(next);
        }
        else if (playAfterSeek is double speed)
        {
            playAfterSeek = null;
            try { Play(speed); }
            catch (Exception error) { Failure = error.Message; }
        }
    }

    public void Dispose()
    {
        player.Release();
        player.Dispose();
    }
}

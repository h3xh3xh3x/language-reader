namespace Reader.Application;

public interface IAudioTransport : IDisposable
{
    int Generation { get; }
    int PositionMs { get; }
    bool Playing { get; }
    bool Ended { get; }
    string? Failure { get; }

    void Play(double speed);
    void Pause();
    void Seek(int positionMs);
}

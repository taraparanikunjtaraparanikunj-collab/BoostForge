namespace BoostForge.Core.Crashes;

/// <summary>Limits restart loops: a game that keeps crashing is not restarted forever.</summary>
public sealed class CrashRestartPolicy
{
    private readonly Queue<DateTimeOffset> _restarts = new();

    public CrashRestartPolicy(int maxRestarts = 3, TimeSpan? window = null)
    {
        MaxRestarts = Math.Max(0, maxRestarts);
        Window = window ?? TimeSpan.FromMinutes(10);
    }

    public int MaxRestarts { get; }
    public TimeSpan Window { get; }

    public bool CanRestart(DateTimeOffset now)
    {
        Prune(now);
        return _restarts.Count < MaxRestarts;
    }

    public void RecordRestart(DateTimeOffset now)
    {
        Prune(now);
        _restarts.Enqueue(now);
    }

    public int RestartsInWindow(DateTimeOffset now)
    {
        Prune(now);
        return _restarts.Count;
    }

    private void Prune(DateTimeOffset now)
    {
        while (_restarts.Count > 0 && now - _restarts.Peek() > Window)
        {
            _restarts.Dequeue();
        }
    }
}

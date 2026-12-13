namespace BoostForge.Core.Network;

/// <summary>One ping result. Failure has Success=false and no RTT.</summary>
public readonly record struct PingSample(
    DateTimeOffset TimeUtc,
    string Host,
    bool Success,
    double RttMs);

public sealed class NetworkStats
{
    public int Sent { get; init; }
    public int Lost { get; init; }
    public double PacketLossPercent { get; init; }
    public double AverageRttMs { get; init; }
    public double MinRttMs { get; init; }
    public double MaxRttMs { get; init; }
    public double JitterMs { get; init; }
    public int Successful => Sent - Lost;

    public static NetworkStats Empty => new();
}

/// <summary>
/// Jitter is the mean absolute difference between consecutive successful RTTs
/// (the same idea as RFC 3550 interarrival jitter, without the smoothing factor).
/// Packet loss is lost / sent * 100.
/// </summary>
public static class JitterCalculator
{
    public static NetworkStats Compute(IReadOnlyList<PingSample> samples)
    {
        if (samples.Count == 0)
        {
            return NetworkStats.Empty;
        }

        var sent = samples.Count;
        var rtts = samples.Where(s => s.Success).Select(s => s.RttMs).ToList();
        var lost = sent - rtts.Count;
        var lossPercent = sent == 0 ? 0 : lost * 100.0 / sent;

        if (rtts.Count == 0)
        {
            return new NetworkStats
            {
                Sent = sent,
                Lost = lost,
                PacketLossPercent = lossPercent
            };
        }

        double jitter = 0;
        if (rtts.Count > 1)
        {
            double sum = 0;
            for (var i = 1; i < rtts.Count; i++)
            {
                sum += Math.Abs(rtts[i] - rtts[i - 1]);
            }

            jitter = sum / (rtts.Count - 1);
        }

        return new NetworkStats
        {
            Sent = sent,
            Lost = lost,
            PacketLossPercent = Math.Round(lossPercent, 1),
            AverageRttMs = Math.Round(rtts.Average(), 1),
            MinRttMs = Math.Round(rtts.Min(), 1),
            MaxRttMs = Math.Round(rtts.Max(), 1),
            JitterMs = Math.Round(jitter, 1)
        };
    }

    public static NetworkStats ComputeForHost(IEnumerable<PingSample> samples, string host)
    {
        var list = samples.Where(s => string.Equals(s.Host, host, StringComparison.OrdinalIgnoreCase)).ToList();
        return Compute(list);
    }
}

/// <summary>Raises a warning only after the jitter stays above the limit for several samples.</summary>
public sealed class JitterAlertEvaluator
{
    private readonly int _samplesToWarn;

    public JitterAlertEvaluator(int samplesToWarn = 3)
    {
        _samplesToWarn = Math.Max(1, samplesToWarn);
    }

    public int OverLimitStreak { get; private set; }
    public bool IsWarning { get; private set; }
    public double LastJitterMs { get; private set; }

    public bool Update(double jitterMs, double limitMs)
    {
        LastJitterMs = jitterMs;
        if (limitMs > 0 && jitterMs > limitMs)
        {
            OverLimitStreak++;
        }
        else
        {
            OverLimitStreak = 0;
        }

        IsWarning = OverLimitStreak >= _samplesToWarn;
        return IsWarning;
    }

    public void Reset()
    {
        OverLimitStreak = 0;
        IsWarning = false;
    }
}

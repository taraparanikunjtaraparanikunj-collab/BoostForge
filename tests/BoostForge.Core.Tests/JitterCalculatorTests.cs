using BoostForge.Core.Network;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class JitterCalculatorTests
{
    private static PingSample Ok(double rtt, int second = 0) =>
        new(new DateTimeOffset(2026, 12, 13, 12, 0, second, TimeSpan.Zero), "1.1.1.1", true, rtt);

    private static PingSample Lost(int second) =>
        new(new DateTimeOffset(2026, 12, 13, 12, 0, second, TimeSpan.Zero), "1.1.1.1", false, 0);

    [Fact]
    public void Jitter_is_mean_absolute_difference_between_consecutive_rtts()
    {
        var stats = JitterCalculator.Compute(new[] { Ok(20, 0), Ok(30, 1), Ok(25, 2) });

        Assert.Equal(7.5, stats.JitterMs, 3);
        Assert.Equal(25, stats.AverageRttMs, 3);
        Assert.Equal(20, stats.MinRttMs, 3);
        Assert.Equal(30, stats.MaxRttMs, 3);
        Assert.Equal(0, stats.PacketLossPercent, 3);
    }

    [Fact]
    public void Packet_loss_is_lost_over_sent()
    {
        var stats = JitterCalculator.Compute(new[] { Ok(20, 0), Lost(1), Ok(22, 2), Lost(3) });

        Assert.Equal(50, stats.PacketLossPercent, 3);
        Assert.Equal(2, stats.Successful);
        Assert.Equal(2, stats.JitterMs, 3);
    }

    [Fact]
    public void All_lost_gives_full_loss_and_zero_jitter()
    {
        var stats = JitterCalculator.Compute(new[] { Lost(0), Lost(1) });

        Assert.Equal(100, stats.PacketLossPercent, 3);
        Assert.Equal(0, stats.JitterMs, 3);
        Assert.Equal(0, stats.AverageRttMs, 3);
    }

    [Fact]
    public void Single_success_has_zero_jitter()
    {
        Assert.Equal(0, JitterCalculator.Compute(new[] { Ok(15) }).JitterMs, 3);
    }

    [Fact]
    public void Empty_sample_list_is_empty_stats()
    {
        var stats = JitterCalculator.Compute(Array.Empty<PingSample>());

        Assert.Equal(0, stats.Sent);
        Assert.Equal(0, stats.JitterMs, 3);
    }

    [Fact]
    public void ComputeForHost_filters_by_host()
    {
        var samples = new[]
        {
            Ok(20, 0),
            new PingSample(DateTimeOffset.UtcNow, "8.8.8.8", true, 200)
        };

        var stats = JitterCalculator.ComputeForHost(samples, "8.8.8.8");

        Assert.Equal(1, stats.Sent);
        Assert.Equal(200, stats.AverageRttMs, 3);
    }

    [Fact]
    public void Warning_needs_three_samples_over_the_limit()
    {
        var evaluator = new JitterAlertEvaluator(samplesToWarn: 3);

        Assert.False(evaluator.Update(40, 30));
        Assert.False(evaluator.Update(41, 30));
        Assert.True(evaluator.Update(45, 30));
        Assert.Equal(3, evaluator.OverLimitStreak);
    }

    [Fact]
    public void Warning_clears_when_jitter_goes_back_under_the_limit()
    {
        var evaluator = new JitterAlertEvaluator(samplesToWarn: 2);
        evaluator.Update(40, 30);
        Assert.True(evaluator.Update(40, 30));

        Assert.False(evaluator.Update(10, 30));
        Assert.False(evaluator.IsWarning);
    }
}

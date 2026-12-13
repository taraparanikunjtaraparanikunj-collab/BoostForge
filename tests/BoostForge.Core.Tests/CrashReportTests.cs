using BoostForge.Core.Crashes;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class CrashReportTests
{
    private static CrashInfo Info() => new()
    {
        GameName = "Example Game: Deluxe?",
        ExecutablePath = @"C:\Games\Example\example.exe",
        ProcessId = 4242,
        StartedUtc = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero),
        ExitedUtc = new DateTimeOffset(2026, 12, 13, 12, 12, 33, TimeSpan.Zero),
        ExitCode = unchecked((int)0xC0000005)
    };

    [Fact]
    public void File_name_has_time_and_a_safe_game_name()
    {
        var name = CrashReport.BuildFileName(Info());

        Assert.Equal("20261213-121233_Example Game_ Deluxe_.txt", name);
        Assert.DoesNotContain(':', name);
        Assert.DoesNotContain('?', name);
    }

    [Fact]
    public void Report_contains_measured_facts_and_event_log_lines()
    {
        var text = CrashReport.Build(Info(), new[] { "Application Error: example.exe failed", "second line\r\nwrapped" });

        Assert.StartsWith(CrashReport.Header, text);
        Assert.Contains("Game: Example Game: Deluxe?", text);
        Assert.Contains(@"Executable: C:\Games\Example\example.exe", text);
        Assert.Contains("Process id: 4242", text);
        Assert.Contains("Exit code: -1073741819 (0xC0000005, access violation)", text);
        Assert.Contains("Run time: 00:12:33", text);
        Assert.Contains("Windows Application event log lines (2):", text);
        Assert.Contains("- Application Error: example.exe failed", text);
        Assert.Contains("- second line wrapped", text);
        Assert.Contains("This file stays on this PC.", text);
    }

    [Fact]
    public void Report_says_when_no_event_log_lines_were_found()
    {
        var text = CrashReport.Build(Info(), Array.Empty<string>());

        Assert.Contains("none found for this process", text);
    }

    [Fact]
    public void Non_zero_exit_code_is_a_crash_and_zero_is_not()
    {
        Assert.True(CrashDetector.IsCrashExit(1));
        Assert.True(CrashDetector.IsCrashExit(unchecked((int)0xC0000005)));
        Assert.False(CrashDetector.IsCrashExit(0));
    }

    [Fact]
    public void Unknown_exit_code_still_shows_hex()
    {
        Assert.Equal("5 (0x00000005)", CrashDetector.DescribeExitCode(5));
    }

    [Fact]
    public void Save_writes_the_file_to_the_crash_folder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "boostforge-crash-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = CrashReport.Save(folder, Info(), new[] { "line" });

            Assert.True(File.Exists(path));
            Assert.Equal(folder, Path.GetDirectoryName(path));
            Assert.Contains(CrashReport.Header, File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public void Restart_policy_limits_restarts_inside_the_window()
    {
        var now = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        var policy = new CrashRestartPolicy(maxRestarts: 2, window: TimeSpan.FromMinutes(10));

        Assert.True(policy.CanRestart(now));
        policy.RecordRestart(now);
        Assert.True(policy.CanRestart(now.AddMinutes(1)));
        policy.RecordRestart(now.AddMinutes(1));
        Assert.False(policy.CanRestart(now.AddMinutes(2)));
        Assert.True(policy.CanRestart(now.AddMinutes(11)));
    }
}

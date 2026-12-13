using BoostForge.Core.Logging;
using BoostForge.Core.Models;
using BoostForge.Core.Services;

namespace BoostForge.Core.Tests;

public sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    public void Advance(TimeSpan span) => UtcNow += span;
}

public sealed class FakeAdmin : IAdminService
{
    public bool IsAdministrator { get; set; } = true;
}

public sealed class FakeProcessController : IProcessController
{
    public List<RunningAppInfo> Apps { get; } = new();
    public List<string> Stopped { get; } = new();
    public List<string> Started { get; } = new();
    public List<(string Name, GamePriority Priority)> Priorities { get; } = new();
    public bool StopSucceeds { get; set; } = true;

    public IReadOnlyList<RunningAppInfo> ListRunningApps() => Apps;

    public bool IsRunning(string executableName) =>
        Apps.Any(a => string.Equals(a.ProcessName, executableName, StringComparison.OrdinalIgnoreCase));

    public bool TryStop(string processName, out string? executablePath, out string message)
    {
        executablePath = Apps.FirstOrDefault(a =>
            string.Equals(a.ProcessName, processName, StringComparison.OrdinalIgnoreCase))?.ExecutablePath;
        if (!StopSucceeds)
        {
            message = "Access denied.";
            return false;
        }

        Stopped.Add(processName);
        message = "Stopped.";
        return true;
    }

    public bool TryStart(string executablePath, out string message)
    {
        Started.Add(executablePath);
        message = "Started " + executablePath;
        return true;
    }

    public bool TrySetPriority(string executableName, GamePriority priority, out string message)
    {
        Priorities.Add((executableName, priority));
        message = $"{executableName} set to {priority} priority.";
        return true;
    }
}

public sealed class FakeRestorePointService : IRestorePointService
{
    public bool Succeeds { get; set; } = true;

    public bool TryCreate(string description, out string message)
    {
        message = Succeeds ? "Restore point created." : "System Protection is off.";
        return Succeeds;
    }
}

public sealed class RecordingLogger : IAppLogger
{
    public List<string> Lines { get; } = new();

    public void Info(string message) => Lines.Add("INFO " + message);
    public void Warn(string message) => Lines.Add("WARN " + message);
    public void Error(string message) => Lines.Add("ERROR " + message);
    public void Step(string title, string detail) => Lines.Add($"CHANGE {title} | {detail}");

    public static RecordingLogger Create() => new();

    public static IAppLogger Null => new NullLogger();
}

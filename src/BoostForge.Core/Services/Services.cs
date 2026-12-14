using BoostForge.Core.Models;

namespace BoostForge.Core.Services;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public interface IAppLogger
{
    void Info(string message);
    void Warn(string message);
    void Error(string message);
    void Step(string title, string detail);
}

public interface IAdminService
{
    bool IsAdministrator { get; }
}

/// <summary>A saved value plus its type, so Restore can write it back exactly.</summary>
public sealed record SettingValue(bool Exists, string? Value, string? Kind);

/// <summary>
/// Uniform, reversible setting storage. Targets:
/// "reg:HKCU\Software\Key|ValueName", "plan:active", "dns:&lt;adapter&gt;".
/// </summary>
public interface ISettingStore
{
    SettingValue Read(string target);
    void Write(string target, string value, string? kind);
    void Delete(string target);
}

public sealed class RunningAppInfo
{
    public string ProcessName { get; init; } = string.Empty;
    public int ProcessId { get; init; }
    public string? ExecutablePath { get; init; }
    public double MemoryMb { get; init; }
    public string? WindowTitle { get; init; }
}

public interface IProcessController
{
    IReadOnlyList<RunningAppInfo> ListRunningApps();
    bool IsRunning(string executableName);
    bool TryStop(string processName, out string? executablePath, out string message);
    bool TryStart(string executablePath, out string message);
    bool TrySetPriority(string executableName, GamePriority priority, out string message);
}

public interface IRestorePointService
{
    bool TryCreate(string description, out string message);
}

public interface IEventLogService
{
    /// <summary>Recent Application log error lines that belong to this process.</summary>
    IReadOnlyList<string> ReadRecentErrors(string executableFileName, DateTimeOffset since, int maxLines);
}

public sealed record ProbeResult(bool Success, double RttMs, string Detail);

public interface INetworkProbe
{
    Task<ProbeResult> ProbeAsync(string host, int timeoutMs, CancellationToken cancellationToken);
}

public sealed class DiscoveredGame
{
    public string Name { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;
    public string Launcher { get; init; } = "Manual";
}

public interface IGameLibraryScanner
{
    IReadOnlyList<DiscoveredGame> Scan();
}

public sealed class ProcessUsage
{
    public string Name { get; init; } = string.Empty;
    public int ProcessId { get; init; }
    public double CpuPercent { get; init; }
    public double MemoryMb { get; init; }
}

public sealed class SystemSnapshot
{
    public double CpuPercent { get; init; }
    public double? GpuPercent { get; init; }
    public string? GpuNote { get; init; }
    public double TotalRamMb { get; init; }
    public double FreeRamMb { get; init; }
    public int ProcessCount { get; init; }
    public List<ProcessUsage> TopCpu { get; init; } = new();
    public List<ProcessUsage> TopMemory { get; init; } = new();
    public string? TemperatureNote { get; init; }
}

public interface IRamCleanupService
{
    /// <summary>Empties working sets of user processes. Returns how many were trimmed.</summary>
    int Clean(out string message);
}

public interface ISystemMonitor
{
    SystemSnapshot Sample();
}

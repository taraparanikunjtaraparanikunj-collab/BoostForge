namespace BoostForge.Core.Models;

public sealed class PausedApp
{
    public string ProcessName { get; set; } = string.Empty;
    public string? ExecutablePath { get; set; }
    public string? Title { get; set; }
    public DateTimeOffset StoppedUtc { get; set; }
}

/// <summary>Everything BoostForge must remember across a restart or reboot.</summary>
public sealed class BoostState
{
    public int SchemaVersion { get; set; } = 1;
    public bool IsBoosted { get; set; }
    public DateTimeOffset? LastBoostUtc { get; set; }
    public DateTimeOffset? LastRestoreUtc { get; set; }
    public List<ChangeRecord> Changes { get; set; } = new();
    public List<PausedApp> PausedApps { get; set; } = new();
    public List<GameProfile> Profiles { get; set; } = new();
    public AppSettings Settings { get; set; } = new();

    public IEnumerable<ChangeRecord> ActiveChanges =>
        Changes.Where(c => c.Status == ChangeStatus.Applied && c.IsReversible);
}

public sealed class AppSettings
{
    public bool UseUltimatePlan { get; set; } = true;
    public bool CreateRestorePoint { get; set; } = true;
    public bool DisableGameDvr { get; set; } = true;
    public bool DisableAnimations { get; set; } = true;
    public bool DisableTransparency { get; set; } = true;
    public bool CleanRam { get; set; } = false;
    public string DnsMode { get; set; } = "Keep";
    public string? DnsAdapterId { get; set; }
    public List<string> BackgroundApps { get; set; } = new();
    public List<string> NetworkHosts { get; set; } = new() { "1.1.1.1", "8.8.8.8" };
    public int JitterLimitMs { get; set; } = 30;
    public string? LastGameExecutable { get; set; }
    public bool AutoRestartOnCrash { get; set; }
    public GamePriority DefaultPriority { get; set; } = GamePriority.High;
}

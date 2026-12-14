using BoostForge.Core.Models;

namespace BoostForge.Core.Changes;

/// <summary>A setting BoostForge intends to change. Nothing is written until ChangeApplier runs.</summary>
public sealed record PlannedChange(
    string Title,
    ChangeCategory Category,
    string Target,
    string NewValue,
    bool RequiresAdmin = false,
    string? ValueKind = null,
    string? Note = null);

public sealed class BoostPlan
{
    public List<PlannedChange> Changes { get; } = new();
    public List<string> BackgroundApps { get; } = new();
    public string? GameExecutable { get; init; }
    public GamePriority Priority { get; init; } = GamePriority.High;
}

public sealed class BoostRequest
{
    public bool UseUltimatePlan { get; init; } = true;
    public bool CreateRestorePoint { get; init; } = true;
    public bool DisableGameDvr { get; init; } = true;
    public bool DisableAnimations { get; init; } = true;
    public bool DisableTransparency { get; init; } = true;
    public string DnsMode { get; init; } = "Keep";
    public string? DnsAdapterId { get; init; }
    public string? GameExecutablePath { get; init; }
    public GamePriority Priority { get; init; } = GamePriority.High;
    public List<string> BackgroundApps { get; init; } = new();
    public bool CleanRam { get; init; } = false;
}

public static class PowerPlanIds
{
    public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    public const string UltimatePerformance = "e9a42b02-d5df-448d-aa00-03f14749eb61";
}

/// <summary>Processes BoostForge never stops. Windows services are never touched at all.</summary>
public static class BackgroundAppPolicy
{
    private static readonly HashSet<string> Protected = new(StringComparer.OrdinalIgnoreCase)
    {
        "system", "registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass",
        "dwm", "explorer", "svchost", "spoolsv", "audiodg", "fontdrvhost", "sihost",
        "taskhostw", "ctfmon", "msmpeng", "mpdefendercoreservice", "securityhealthservice",
        "securityhealthsystray", "startmenuexperiencehost", "searchhost", "shellexperiencehost",
        "boostforge", "idle", "memory compression",
        "windefend", "mpcmdrun", "nissrv", "securityhealthhost", "sgrmbroker"
    };

    public static bool IsProtected(string processName) =>
        string.IsNullOrWhiteSpace(processName) ||
        Protected.Contains(processName) ||
        Protected.Contains(Models.PathTools.FileNameWithoutExtension(processName));

    public static IReadOnlyCollection<string> ProtectedNames => Protected;
}

public static class BoostPlanFactory
{
    public const string RegistryPrefix = "reg:";
    public const string DnsPrefix = "dns:";
    public const string PowerPlanTarget = "plan:active";

    public static string RegistryTarget(string hive, string subKey, string valueName) =>
        $"{RegistryPrefix}{hive}\\{subKey}|{valueName}";

    public static string DnsTarget(string adapterId) => $"{DnsPrefix}{adapterId}";

    public static BoostPlan Build(BoostRequest request)
    {
        var plan = new BoostPlan
        {
            GameExecutable = request.GameExecutablePath,
            Priority = request.Priority
        };

        plan.Changes.Add(request.UseUltimatePlan
            ? new PlannedChange("Power plan: Ultimate Performance", ChangeCategory.PowerPlan,
                PowerPlanTarget, PowerPlanIds.UltimatePerformance, RequiresAdmin: true,
                Note: "Ultimate Performance removes core parking. Falls back to High Performance when missing.")
            : new PlannedChange("Power plan: High Performance", ChangeCategory.PowerPlan,
                PowerPlanTarget, PowerPlanIds.HighPerformance, RequiresAdmin: true));

        if (request.DisableGameDvr)
        {
            plan.Changes.Add(Reg("Game DVR: background recording off", "HKCU",
                @"System\GameConfigStore", "GameDVR_Enabled", "0"));
            plan.Changes.Add(Reg("Game DVR: App Capture off", "HKCU",
                @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", "0"));
            plan.Changes.Add(Reg("Game Bar: background capture policy off", "HKLM",
                @"SOFTWARE\Microsoft\PolicyManager\default\ApplicationManagement\AllowGameDVR",
                "value", "0", requiresAdmin: true));
        }

        if (request.DisableAnimations)
        {
            plan.Changes.Add(Reg("Windows animations off", "HKCU",
                @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", valueKind: "string"));
            plan.Changes.Add(Reg("Visual effects set to performance", "HKCU",
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects",
                "VisualFXSetting", "2"));
        }

        if (request.DisableTransparency)
        {
            plan.Changes.Add(Reg("Windows transparency off", "HKCU",
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "EnableTransparency", "0"));
        }

        if (!string.IsNullOrWhiteSpace(request.GameExecutablePath))
        {
            plan.Changes.Add(Reg("GPU preference: High performance", "HKCU",
                @"Software\Microsoft\DirectX\UserGpuPreferences",
                request.GameExecutablePath, "GpuPreference=2;", valueKind: "string",
                note: "Windows stores this per executable path."));
        }

        var dnsServers = Network.DnsPresets.GetServers(request.DnsMode);
        if (dnsServers is not null)
        {
            plan.Changes.Add(new PlannedChange(
                $"DNS: {request.DnsMode}",
                ChangeCategory.Dns,
                DnsTarget(request.DnsAdapterId ?? "primary"),
                Network.DnsPresets.Format(dnsServers),
                RequiresAdmin: true));
        }

        foreach (var app in request.BackgroundApps)
        {
            if (!BackgroundAppPolicy.IsProtected(app) && !plan.BackgroundApps.Contains(app, StringComparer.OrdinalIgnoreCase))
            {
                plan.BackgroundApps.Add(app);
            }
        }

        return plan;
    }

    private static PlannedChange Reg(
        string title,
        string hive,
        string subKey,
        string valueName,
        string newValue,
        bool requiresAdmin = false,
        string valueKind = "dword",
        string? note = null) =>
        new(title, ChangeCategory.Registry, RegistryTarget(hive, subKey, valueName), newValue,
            requiresAdmin, valueKind, note);
}

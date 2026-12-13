using System.Text.Json.Serialization;

namespace BoostForge.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ChangeStatus
{
    Applied,
    Restored,
    Failed,
    Skipped
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ChangeCategory
{
    PowerPlan,
    Registry,
    Dns,
    BackgroundApp,
    ProcessPriority,
    RestorePoint
}

/// <summary>
/// One saved change. The old value is written here before the new value is applied,
/// so Restore can put the system back exactly, also after a reboot.
/// </summary>
public sealed class ChangeRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ChangeCategory Category { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public bool OldExisted { get; set; }
    public string? OldValue { get; set; }
    public string? OldKind { get; set; }
    public string? NewValue { get; set; }
    public string? NewKind { get; set; }
    public ChangeStatus Status { get; set; } = ChangeStatus.Applied;
    public DateTimeOffset AppliedUtc { get; set; }
    public DateTimeOffset? RestoredUtc { get; set; }
    public string? Note { get; set; }

    /// <summary>Power plan, registry and DNS targets can be written back. Process priority dies with the process.</summary>
    [JsonIgnore]
    public bool IsReversible => Category is ChangeCategory.PowerPlan or ChangeCategory.Registry or ChangeCategory.Dns;
}

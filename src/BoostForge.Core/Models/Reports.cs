namespace BoostForge.Core.Models;

/// <summary>Outcome of one step. A skipped step made no change.</summary>
public sealed class ChangeResult
{
    public string Title { get; init; } = string.Empty;
    public ChangeStatus Status { get; init; }
    public string Message { get; init; } = string.Empty;
    public ChangeRecord? Record { get; init; }

    public static ChangeResult Applied(ChangeRecord record) => new()
    {
        Title = record.Title,
        Status = ChangeStatus.Applied,
        Message = $"{record.Target} = {record.NewValue} (old: {(record.OldExisted ? record.OldValue : "not set")})",
        Record = record
    };

    public static ChangeResult Restored(ChangeRecord record) => new()
    {
        Title = record.Title,
        Status = ChangeStatus.Restored,
        Message = record.OldExisted
            ? $"{record.Target} put back to {record.OldValue}"
            : $"{record.Target} removed again",
        Record = record
    };

    public static ChangeResult Skipped(string title, string message) => new()
    {
        Title = title,
        Status = ChangeStatus.Skipped,
        Message = message
    };

    public static ChangeResult Failed(string title, string message) => new()
    {
        Title = title,
        Status = ChangeStatus.Failed,
        Message = message
    };

    /// <summary>A step that is logged and reported but saves no value (restore point, process priority).</summary>
    public static ChangeResult Info(string title, string message) => new()
    {
        Title = title,
        Status = ChangeStatus.Applied,
        Message = message
    };
}

public sealed class BoostReport
{
    public DateTimeOffset StartedUtc { get; init; }
    public bool IsAdministrator { get; init; }
    public List<ChangeResult> Steps { get; } = new();

    public IReadOnlyList<ChangeResult> Applied =>
        Steps.Where(s => s.Status == ChangeStatus.Applied).ToList();

    public IReadOnlyList<ChangeResult> Skipped =>
        Steps.Where(s => s.Status == ChangeStatus.Skipped).ToList();

    public IReadOnlyList<ChangeResult> Failed =>
        Steps.Where(s => s.Status == ChangeStatus.Failed).ToList();

    public bool Boosted => Steps.Any(s => s.Status == ChangeStatus.Applied && s.Record is not null);

    public string Summary =>
        $"{Applied.Count} applied, {Skipped.Count} skipped, {Failed.Count} failed";
}

public sealed class RestoreReport
{
    public DateTimeOffset StartedUtc { get; init; }
    public List<ChangeResult> Steps { get; } = new();

    public IReadOnlyList<ChangeResult> Failures =>
        Steps.Where(s => s.Status == ChangeStatus.Failed).ToList();

    public bool FullyRestored => Failures.Count == 0;

    public string Summary => FullyRestored
        ? "All saved values are back."
        : $"{Failures.Count} value(s) could not be put back. See the list below.";
}

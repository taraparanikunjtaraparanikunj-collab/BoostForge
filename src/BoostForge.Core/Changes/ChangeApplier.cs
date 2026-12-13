using BoostForge.Core.Models;
using BoostForge.Core.Services;

namespace BoostForge.Core.Changes;

/// <summary>
/// Applies one planned change. The old value is read first and kept in the record,
/// so it can always be written back. No old value means no change is made.
/// </summary>
public sealed class ChangeApplier
{
    private readonly IClock _clock;
    private readonly IAppLogger _log;

    public ChangeApplier(IClock clock, IAppLogger log)
    {
        _clock = clock;
        _log = log;
    }

    public ChangeResult Apply(PlannedChange change, ISettingStore store, bool isAdministrator)
    {
        if (change.RequiresAdmin && !isAdministrator)
        {
            var message = "Needs administrator rights. Skipped, nothing changed.";
            _log.Warn($"{change.Title}: {message}");
            return ChangeResult.Skipped(change.Title, message);
        }

        SettingValue old;
        try
        {
            old = store.Read(change.Target);
        }
        catch (Exception ex)
        {
            _log.Error($"{change.Title}: could not read old value: {ex.Message}");
            return ChangeResult.Failed(change.Title, "Could not read the old value: " + ex.Message);
        }

        try
        {
            store.Write(change.Target, change.NewValue, change.ValueKind);
        }
        catch (Exception ex)
        {
            _log.Error($"{change.Title}: write failed: {ex.Message}");
            return ChangeResult.Failed(change.Title, "Write failed: " + ex.Message);
        }

        var record = new ChangeRecord
        {
            Category = change.Category,
            Title = change.Title,
            Target = change.Target,
            OldExisted = old.Exists,
            OldValue = old.Value,
            OldKind = old.Kind,
            NewValue = change.NewValue,
            NewKind = change.ValueKind,
            Status = ChangeStatus.Applied,
            AppliedUtc = _clock.UtcNow,
            Note = change.Note
        };

        _log.Step(change.Title,
            $"{change.Target}: {Describe(old.Exists, old.Value)} -> {change.NewValue}");
        return ChangeResult.Applied(record);
    }

    /// <summary>Writes the saved old value back. A value that did not exist is removed again.</summary>
    public ChangeResult Revert(ChangeRecord record, ISettingStore store)
    {
        try
        {
            if (record.OldExisted)
            {
                store.Write(record.Target, record.OldValue ?? string.Empty, record.OldKind);
            }
            else
            {
                store.Delete(record.Target);
            }
        }
        catch (Exception ex)
        {
            record.Status = ChangeStatus.Failed;
            _log.Error($"{record.Title}: restore failed: {ex.Message}");
            return ChangeResult.Failed(record.Title, "Restore failed: " + ex.Message);
        }

        record.Status = ChangeStatus.Restored;
        record.RestoredUtc = _clock.UtcNow;
        _log.Step("Restore: " + record.Title,
            $"{record.Target}: {Describe(true, record.NewValue)} -> {Describe(record.OldExisted, record.OldValue)}");
        return ChangeResult.Restored(record);
    }

    private static string Describe(bool exists, string? value) => exists ? value ?? "(empty)" : "(not set)";
}

/// <summary>Restores every applied, reversible change, newest first.</summary>
public sealed class RestoreService
{
    private readonly IClock _clock;
    private readonly IAppLogger _log;

    public RestoreService(IClock clock, IAppLogger log)
    {
        _clock = clock;
        _log = log;
    }

    public RestoreReport Restore(BoostState state, ISettingStore store)
    {
        var report = new RestoreReport { StartedUtc = _clock.UtcNow };
        var applier = new ChangeApplier(_clock, _log);

        var pending = state.Changes
            .Where(c => c.Status == ChangeStatus.Applied && c.IsReversible)
            .OrderByDescending(c => c.AppliedUtc)
            .ToList();

        if (pending.Count == 0)
        {
            report.Steps.Add(ChangeResult.Skipped("Restore", "No saved change to put back."));
        }

        foreach (var record in pending)
        {
            report.Steps.Add(applier.Revert(record, store));
        }

        return report;
    }
}

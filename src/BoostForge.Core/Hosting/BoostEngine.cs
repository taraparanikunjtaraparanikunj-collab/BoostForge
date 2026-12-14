using BoostForge.Core.Changes;
using BoostForge.Core.Models;
using BoostForge.Core.Services;
using BoostForge.Core.State;

namespace BoostForge.Core.Hosting;

/// <summary>
/// Runs the boost and the restore. Every change goes through ChangeApplier, which keeps
/// the old value in state.json before writing. Restore reads the same state.json, so it
/// also works after a reboot.
/// </summary>
public sealed class BoostEngine
{
    private readonly ISettingStore _store;
    private readonly IProcessController _processes;
    private readonly IStateStore _stateStore;
    private readonly IRestorePointService _restorePoints;
    private readonly IAdminService _admin;
    private readonly IClock _clock;
    private readonly IAppLogger _log;
    private readonly IRamCleanupService? _ramCleanup;

    public BoostEngine(
        ISettingStore store,
        IProcessController processes,
        IStateStore stateStore,
        IRestorePointService restorePoints,
        IAdminService admin,
        IClock clock,
        IAppLogger log,
        IRamCleanupService? ramCleanup = null)
    {
        _store = store;
        _processes = processes;
        _stateStore = stateStore;
        _restorePoints = restorePoints;
        _admin = admin;
        _clock = clock;
        _log = log;
        _ramCleanup = ramCleanup;
    }

    public BoostReport Boost(BoostRequest request)
    {
        var report = new BoostReport
        {
            StartedUtc = _clock.UtcNow,
            IsAdministrator = _admin.IsAdministrator
        };
        var state = _stateStore.Load();

        if (state.IsBoosted || state.ActiveChanges.Any())
        {
            report.Steps.Add(ChangeResult.Skipped("Boost",
                "A boost is already active. Press Restore first to put the saved values back."));
            _log.Warn("Boost refused: a previous boost is still active.");
            return report;
        }

        var plan = BoostPlanFactory.Build(request);
        var applier = new ChangeApplier(_clock, _log);

        AddRestorePointStep(request, report);

        foreach (var change in plan.Changes)
        {
            var result = applier.Apply(change, _store, _admin.IsAdministrator);
            if (result.Status == ChangeStatus.Failed &&
                change.Category == ChangeCategory.PowerPlan &&
                change.NewValue == PowerPlanIds.UltimatePerformance)
            {
                report.Steps.Add(ChangeResult.Skipped(change.Title,
                    "Ultimate Performance is not available on this PC. Trying High Performance."));
                result = applier.Apply(change with
                {
                    Title = "Power plan: High Performance",
                    NewValue = PowerPlanIds.HighPerformance
                }, _store, _admin.IsAdministrator);
            }

            report.Steps.Add(result);
            if (result.Record is { } record)
            {
                state.Changes.Add(record);
            }
        }

        AddBackgroundAppSteps(plan, state, report);
        AddPriorityStep(plan, report);
        AddRamCleanupStep(request, report);

        state.IsBoosted = state.Changes.Any(c => c.Status == ChangeStatus.Applied);
        state.LastBoostUtc = _clock.UtcNow;
        state.Settings.LastGameExecutable = request.GameExecutablePath ?? state.Settings.LastGameExecutable;
        _stateStore.Save(state);
        _log.Info($"Boost finished: {report.Summary}.");
        return report;
    }

    public RestoreReport Restore(bool restartPausedApps = true)
    {
        var state = _stateStore.Load();
        var report = new RestoreReport { StartedUtc = _clock.UtcNow };
        var restore = new RestoreService(_clock, _log);

        report.Steps.AddRange(restore.Restore(state, _store).Steps);

        foreach (var app in state.PausedApps.ToList())
        {
            if (!restartPausedApps || string.IsNullOrWhiteSpace(app.ExecutablePath))
            {
                report.Steps.Add(ChangeResult.Skipped($"Restart {app.ProcessName}",
                    "Not restarted. Start it yourself when you need it."));
                continue;
            }

            if (_processes.TryStart(app.ExecutablePath, out var message))
            {
                state.PausedApps.Remove(app);
                report.Steps.Add(ChangeResult.Info($"Restarted {app.ProcessName}", message));
            }
            else
            {
                report.Steps.Add(ChangeResult.Failed($"Restart {app.ProcessName}", message));
            }
        }

        state.IsBoosted = state.Changes.Any(c => c.Status == ChangeStatus.Applied);
        state.LastRestoreUtc = _clock.UtcNow;
        _stateStore.Save(state);
        _log.Info($"Restore finished: {report.Summary}");
        return report;
    }

    public BoostState CurrentState() => _stateStore.Load();

    private void AddRestorePointStep(BoostRequest request, BoostReport report)
    {
        if (!request.CreateRestorePoint)
        {
            report.Steps.Add(ChangeResult.Skipped("System restore point", "Turned off in settings. No restore point made."));
            return;
        }

        if (!_admin.IsAdministrator)
        {
            report.Steps.Add(ChangeResult.Skipped("System restore point",
                "Needs administrator rights. No restore point made. BoostForge still saved every old value."));
            return;
        }

        if (_restorePoints.TryCreate("BoostForge: before boost", out var message))
        {
            report.Steps.Add(ChangeResult.Info("System restore point", message));
        }
        else
        {
            report.Steps.Add(ChangeResult.Skipped("System restore point",
                "Windows did not make a restore point: " + message + " Every old value is still saved in state.json."));
        }
    }

    private void AddBackgroundAppSteps(BoostPlan plan, BoostState state, BoostReport report)
    {
        foreach (var app in plan.BackgroundApps)
        {
            if (_processes.TryStop(app, out var path, out var message))
            {
                state.PausedApps.Add(new PausedApp
                {
                    ProcessName = app,
                    ExecutablePath = path,
                    Title = app,
                    StoppedUtc = _clock.UtcNow
                });
                report.Steps.Add(ChangeResult.Info($"Stopped {app}",
                    "Closed by Boost. Restore starts it again."));
            }
            else
            {
                report.Steps.Add(ChangeResult.Skipped($"Stop {app}", message));
            }
        }
    }

    private void AddPriorityStep(BoostPlan plan, BoostReport report)
    {
        if (string.IsNullOrWhiteSpace(plan.GameExecutable))
        {
            return;
        }

        if (plan.Priority == GamePriority.Normal)
        {
            report.Steps.Add(ChangeResult.Skipped("Game priority", "Set to Normal. No priority change needed."));
            return;
        }

        var name = Path.GetFileNameWithoutExtension(plan.GameExecutable);
        if (_processes.TrySetPriority(name, plan.Priority, out var message))
        {
            report.Steps.Add(ChangeResult.Info("Game priority",
                message + " This ends when the game closes; nothing is saved to the registry."));
        }
        else
        {
            report.Steps.Add(ChangeResult.Skipped("Game priority", message));
        }
    }

    private void AddRamCleanupStep(BoostRequest request, BoostReport report)
    {
        if (!request.CleanRam)
        {
            return;
        }

        if (_ramCleanup is null)
        {
            report.Steps.Add(ChangeResult.Skipped("Clean RAM",
                "RAM cleanup is not available on this build."));
            return;
        }

        try
        {
            var count = _ramCleanup.Clean(out var message);
            report.Steps.Add(ChangeResult.Info("Clean RAM",
                $"{message} Note: RAM cleanup is experimental and may not improve FPS."));
        }
        catch (Exception ex)
        {
            report.Steps.Add(ChangeResult.Failed("Clean RAM", ex.Message));
        }
    }
}

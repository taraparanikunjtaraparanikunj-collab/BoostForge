using System.Diagnostics;
using BoostForge.Core.Crashes;
using BoostForge.Core.Models;
using BoostForge.Core.Services;
using BoostForge.Core.State;

namespace BoostForge.App.Services;

/// <summary>
/// Starts one game, waits for it to exit and writes a crash report when the exit code is not zero.
/// Restarts only when the profile allows it and the restart limit is not reached.
/// </summary>
public sealed class CrashGuardService
{
    private readonly IEventLogService _events;
    private readonly IAppLogger _log;
    private readonly IClock _clock;
    private CancellationTokenSource? _cts;

    public CrashGuardService(IEventLogService events, IAppLogger log, IClock clock)
    {
        _events = events;
        _log = log;
        _clock = clock;
    }

    public event Action<CrashInfo, string>? CrashReportSaved;

    public event Action<string>? StatusChanged;

    public bool IsWatching => _cts is { IsCancellationRequested: false };

    public string? WatchingName { get; private set; }

    public void Start(GameProfile profile)
    {
        Stop();
        WatchingName = profile.Name;
        _cts = new CancellationTokenSource();
        StatusChanged?.Invoke("Watching " + profile.Name);
        _ = Task.Run(() => WatchLoopAsync(profile, _cts.Token));
    }

    public void Stop()
    {
        try
        {
            _cts?.Cancel();
            _cts?.Dispose();
        }
        catch (Exception)
        {
        }

        _cts = null;
        WatchingName = null;
        StatusChanged?.Invoke("Crash guard is idle.");
    }

    private async Task WatchLoopAsync(GameProfile profile, CancellationToken token)
    {
        var policy = new CrashRestartPolicy(maxRestarts: 3, window: TimeSpan.FromMinutes(10));

        while (!token.IsCancellationRequested)
        {
            Process process;
            var startedUtc = _clock.UtcNow;
            try
            {
                var startInfo = new ProcessStartInfo(profile.ExecutablePath)
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(profile.ExecutablePath) ?? string.Empty
                };
                process = Process.Start(startInfo)
                          ?? throw new InvalidOperationException("The game did not start.");
            }
            catch (Exception ex)
            {
                _log.Error($"Crash guard could not start {profile.ExecutablePath}: {ex.Message}");
                StatusChanged?.Invoke("Could not start the game: " + ex.Message);
                return;
            }

            var processId = process.Id;
            try
            {
                if (profile.Priority != GamePriority.Normal)
                {
                    process.PriorityClass = profile.Priority switch
                    {
                        GamePriority.High => ProcessPriorityClass.High,
                        _ => ProcessPriorityClass.AboveNormal
                    };
                }
            }
            catch (Exception ex)
            {
                _log.Warn($"Could not set priority for {profile.Name}: {ex.Message}");
            }

            StatusChanged?.Invoke("Running " + profile.Name + " (pid " + processId + ")");

            try
            {
                await process.WaitForExitAsync(token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            var exitCode = process.ExitCode;
            process.Dispose();

            if (!CrashDetector.IsCrashExit(exitCode))
            {
                _log.Info($"{profile.Name} closed normally (exit code 0).");
                StatusChanged?.Invoke(profile.Name + " closed normally.");
                return;
            }

            var crash = new CrashInfo
            {
                GameName = profile.Name,
                ExecutablePath = profile.ExecutablePath,
                ProcessId = processId,
                StartedUtc = startedUtc,
                ExitedUtc = _clock.UtcNow,
                ExitCode = exitCode
            };

            var logLines = _events.ReadRecentErrors(
                PathTools.FileName(profile.ExecutablePath),
                startedUtc.AddSeconds(-5),
                40);

            string reportPath;
            try
            {
                reportPath = CrashReport.Save(BoostForgePaths.CrashFolder, crash, logLines);
            }
            catch (Exception ex)
            {
                reportPath = string.Empty;
                _log.Error("Could not save the crash report: " + ex.Message);
            }

            _log.Warn($"{profile.Name} crashed: {CrashDetector.DescribeExitCode(exitCode)}. Report: {reportPath}");
            CrashReportSaved?.Invoke(crash, reportPath);

            if (!profile.AutoRestartOnCrash)
            {
                StatusChanged?.Invoke(profile.Name + " crashed. Auto-restart is off.");
                return;
            }

            if (!policy.CanRestart(_clock.UtcNow))
            {
                StatusChanged?.Invoke(profile.Name + " crashed 3 times in 10 minutes. Restarts stopped.");
                return;
            }

            policy.RecordRestart(_clock.UtcNow);
            StatusChanged?.Invoke(profile.Name + " crashed. Restarting in 3 seconds.");
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3), token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}

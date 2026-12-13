using BoostForge.Core.Services;

namespace BoostForge.App.Services;

/// <summary>
/// Windows limits restore points to about one per 24 hours. A refusal is reported as skipped,
/// and the boost continues because every old value is still saved in state.json.
/// </summary>
public sealed class RestorePointService : IRestorePointService
{
    public bool TryCreate(string description, out string message)
    {
        var safeDescription = description.Replace("'", "''");
        var script =
            "Checkpoint-Computer -Description '" + safeDescription +
            "' -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop; Write-Output 'created'";

        var (exitCode, output) = CommandRunner.Run(
            "powershell.exe",
            "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + script + "\"",
            180000);

        if (exitCode == 0)
        {
            message = "Restore point created.";
            return true;
        }

        message = CommandRunner.FirstLine(output);
        if (string.IsNullOrWhiteSpace(message))
        {
            message = "PowerShell exit code " + exitCode + ".";
        }

        return false;
    }
}

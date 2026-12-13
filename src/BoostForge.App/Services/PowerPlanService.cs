using System.Text.RegularExpressions;
using BoostForge.Core.Changes;

namespace BoostForge.App.Services;

public sealed class PowerPlanService
{
    private static readonly Dictionary<string, string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        [PowerPlanIds.Balanced] = "Balanced",
        [PowerPlanIds.HighPerformance] = "High performance",
        [PowerPlanIds.UltimatePerformance] = "Ultimate performance"
    };

    private static readonly Regex GuidPattern = new(
        "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}",
        RegexOptions.Compiled);

    public string? GetActivePlanId()
    {
        var (exitCode, output) = CommandRunner.Run("powercfg", "/getactivescheme", 15000);
        if (exitCode != 0)
        {
            return null;
        }

        var match = GuidPattern.Match(output);
        return match.Success ? match.Value.ToLowerInvariant() : null;
    }

    public string DescribePlan(string? planId)
    {
        if (string.IsNullOrWhiteSpace(planId))
        {
            return "Unknown";
        }

        return KnownNames.TryGetValue(planId, out var name) ? $"{name} ({planId})" : planId;
    }

    public void SetActivePlan(string planId)
    {
        var (exitCode, output) = CommandRunner.Run("powercfg", "/setactive " + planId, 30000);
        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"powercfg /setactive failed with exit code {exitCode}. {CommandRunner.FirstLine(output)}");
        }
    }
}

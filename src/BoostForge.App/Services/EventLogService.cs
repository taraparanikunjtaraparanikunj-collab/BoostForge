using System.Diagnostics;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

public sealed class EventLogService : IEventLogService
{
    public IReadOnlyList<string> ReadRecentErrors(string executableFileName, DateTimeOffset since, int maxLines)
    {
        var results = new List<string>();
        try
        {
            using var log = new EventLog("Application");
            var sinceLocal = since.ToLocalTime().DateTime;

            for (var i = log.Entries.Count - 1; i >= 0 && results.Count < maxLines; i--)
            {
                var entry = log.Entries[i];
                if (entry.TimeGenerated < sinceLocal)
                {
                    break;
                }

                if (entry.EntryType != EventLogEntryType.Error && entry.EntryType != EventLogEntryType.Warning)
                {
                    continue;
                }

                var message = entry.Message ?? string.Empty;
                if (!message.Contains(executableFileName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                results.Add(
                    $"{entry.TimeGenerated:yyyy-MM-dd HH:mm:ss} [{entry.Source}] {FirstLine(message)}");
            }
        }
        catch (Exception)
        {
            // The Application log can be unreadable on locked down systems. The report says "none found".
            return Array.Empty<string>();
        }

        return results;
    }

    private static string FirstLine(string text)
    {
        var line = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Trim() ?? string.Empty;
        return line.Length > 400 ? line[..400] : line;
    }
}

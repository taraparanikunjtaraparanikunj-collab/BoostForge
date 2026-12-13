using System.Globalization;
using System.Text;

namespace BoostForge.Core.Crashes;

public sealed class CrashInfo
{
    public string GameName { get; init; } = string.Empty;
    public string ExecutablePath { get; init; } = string.Empty;
    public int ProcessId { get; init; }
    public DateTimeOffset StartedUtc { get; init; }
    public DateTimeOffset ExitedUtc { get; init; }
    public int ExitCode { get; init; }
}

public static class CrashDetector
{
    public static bool IsCrashExit(int exitCode) => exitCode != 0;

    public static string DescribeExitCode(int exitCode)
    {
        var hex = "0x" + unchecked((uint)exitCode).ToString("X8", CultureInfo.InvariantCulture);
        var known = unchecked((uint)exitCode) switch
        {
            0xC0000005u => "access violation",
            0xC0000409u => "stack buffer overrun / fail fast",
            0xC00000FDu => "stack overflow",
            0xC000001Du => "illegal instruction",
            0xC0000135u => "DLL not found",
            0xC0000142u => "DLL initialization failed",
            0x80000003u => "breakpoint",
            _ => null
        };

        return known is null
            ? $"{exitCode} ({hex})"
            : $"{exitCode} ({hex}, {known})";
    }
}

/// <summary>
/// Crash report text is plain and stable so it can be compared in tests and read by hand.
/// </summary>
public static class CrashReport
{
    public const string Header = "BoostForge crash report";

    public static string BuildFileName(CrashInfo info)
    {
        var name = Sanitize(string.IsNullOrWhiteSpace(info.GameName)
            ? Models.PathTools.FileNameWithoutExtension(info.ExecutablePath)
            : info.GameName);
        return $"{info.ExitedUtc:yyyyMMdd-HHmmss}_{name}.txt";
    }

    public static string Build(CrashInfo info, IEnumerable<string> eventLogLines)
    {
        var lines = eventLogLines?.ToList() ?? new List<string>();
        var builder = new StringBuilder();
        builder.AppendLine(Header);
        builder.AppendLine($"Generated: {info.ExitedUtc:yyyy-MM-dd HH:mm:ss}Z");
        builder.AppendLine($"Game: {info.GameName}");
        builder.AppendLine($"Executable: {info.ExecutablePath}");
        builder.AppendLine($"Process id: {info.ProcessId}");
        builder.AppendLine($"Started: {info.StartedUtc:yyyy-MM-dd HH:mm:ss}Z");
        builder.AppendLine($"Exited: {info.ExitedUtc:yyyy-MM-dd HH:mm:ss}Z");
        builder.AppendLine($"Exit code: {CrashDetector.DescribeExitCode(info.ExitCode)}");

        var duration = info.ExitedUtc - info.StartedUtc;
        builder.AppendLine($"Run time: {duration:hh\\:mm\\:ss}");
        builder.AppendLine();

        if (lines.Count == 0)
        {
            builder.AppendLine("Windows Application event log lines: none found for this process.");
        }
        else
        {
            builder.AppendLine($"Windows Application event log lines ({lines.Count}):");
            foreach (var line in lines)
            {
                builder.AppendLine("- " + line.ReplaceLineEndings(" ").Trim());
            }
        }

        builder.AppendLine();
        builder.AppendLine("Saved by BoostForge. This file stays on this PC.");
        return builder.ToString();
    }

    public static string Sanitize(string name)
    {
        // Windows rules, on purpose: the same name must be safe when the test runs on Linux.
        var invalid = new[] { '<', '>', ':', '"', '/', '\\', '|', '?', '*' };
        var cleaned = new string(name
                .Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c)
                .ToArray())
            .Trim();
        if (cleaned.Length == 0)
        {
            cleaned = "game";
        }

        return cleaned.Length > 60 ? cleaned[..60] : cleaned;
    }

    /// <summary>Writes the report and returns the full path. The folder is created when missing.</summary>
    public static string Save(string crashFolder, CrashInfo info, IEnumerable<string> eventLogLines)
    {
        Directory.CreateDirectory(crashFolder);
        var path = Path.Combine(crashFolder, BuildFileName(info));
        File.WriteAllText(path, Build(info, eventLogLines));
        return path;
    }
}

namespace BoostForge.Core.Logging;

using BoostForge.Core.Services;

/// <summary>Plain text log, one line per event. No telemetry, always local.</summary>
public sealed class FileLogger : IAppLogger
{
    private const long MaxBytes = 2 * 1024 * 1024;

    private readonly object _gate = new();
    private readonly string _path;
    private readonly IClock _clock;

    public FileLogger(string path, IClock? clock = null)
    {
        _path = path;
        _clock = clock ?? new SystemClock();
        var directory = System.IO.Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    public string Path => _path;

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    public void Error(string message) => Write("ERROR", message);

    public void Step(string title, string detail) => Write("CHANGE", $"{title} | {detail}");

    private void Write(string level, string message)
    {
        var line = $"{_clock.UtcNow:yyyy-MM-dd HH:mm:ss'Z'} [{level}] {message}{Environment.NewLine}";
        lock (_gate)
        {
            try
            {
                RotateIfNeeded();
                File.AppendAllText(_path, line);
            }
            catch (IOException)
            {
                // A full or locked disk must never stop a running boost.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private void RotateIfNeeded()
    {
        var info = new FileInfo(_path);
        if (info.Exists && info.Length > MaxBytes)
        {
            File.Move(_path, _path + ".1", overwrite: true);
        }
    }

    /// <summary>Last lines of the log file, newest last. Empty when the file is missing.</summary>
    public static string Tail(string path, int lines)
    {
        try
        {
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            var all = File.ReadAllLines(path);
            var start = Math.Max(0, all.Length - lines);
            return string.Join(Environment.NewLine, all[start..]);
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }
}

public sealed class NullLogger : IAppLogger
{
    public void Info(string message) { }
    public void Warn(string message) { }
    public void Error(string message) { }
    public void Step(string title, string detail) { }
}

using System.Diagnostics;
using BoostForge.Core.Changes;
using BoostForge.Core.Models;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

public sealed class ProcessController : IProcessController
{
    public IReadOnlyList<RunningAppInfo> ListRunningApps()
    {
        var apps = new List<RunningAppInfo>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                if (process.MainWindowHandle == IntPtr.Zero || process.Id == Environment.ProcessId)
                {
                    continue;
                }

                string? path = null;
                try
                {
                    path = process.MainModule?.FileName;
                }
                catch (Exception)
                {
                    // Some processes block module access. The name is still usable.
                }

                apps.Add(new RunningAppInfo
                {
                    ProcessName = process.ProcessName,
                    ProcessId = process.Id,
                    ExecutablePath = path,
                    MemoryMb = Math.Round(process.WorkingSet64 / 1048576.0, 1),
                    WindowTitle = process.MainWindowTitle
                });
            }
            catch (Exception)
            {
            }
            finally
            {
                process.Dispose();
            }
        }

        return apps
            .Where(a => !BackgroundAppPolicy.IsProtected(a.ProcessName))
            .OrderByDescending(a => a.MemoryMb)
            .ToList();
    }

    public bool IsRunning(string executableName)
    {
        var name = PathTools.FileNameWithoutExtension(executableName);
        try
        {
            return Process.GetProcessesByName(name).Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool TryStop(string processName, out string? executablePath, out string message)
    {
        executablePath = null;
        var name = PathTools.FileNameWithoutExtension(processName);

        if (BackgroundAppPolicy.IsProtected(name))
        {
            message = $"{name} is a protected Windows app. It is never stopped.";
            return false;
        }

        Process[] processes;
        try
        {
            processes = Process.GetProcessesByName(name);
        }
        catch (Exception ex)
        {
            message = "Could not list " + name + ": " + ex.Message;
            return false;
        }

        if (processes.Length == 0)
        {
            message = "Not running. Nothing to stop.";
            return false;
        }

        foreach (var process in processes)
        {
            using (process)
            {
                if (executablePath is null)
                {
                    try
                    {
                        executablePath = process.MainModule?.FileName;
                    }
                    catch (Exception)
                    {
                    }
                }

                try
                {
                    process.Kill();
                }
                catch (Exception ex)
                {
                    message = "Could not stop " + name + ": " + ex.Message;
                    return false;
                }
            }
        }

        message = "Stopped " + name + ".";
        return true;
    }

    public bool TryStart(string executablePath, out string message)
    {
        if (!File.Exists(executablePath))
        {
            message = "File not found: " + executablePath;
            return false;
        }

        try
        {
            var startInfo = new ProcessStartInfo(executablePath)
            {
                WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty,
                UseShellExecute = true
            };
            using var process = Process.Start(startInfo);
            message = "Started " + executablePath;
            return process is not null;
        }
        catch (Exception ex)
        {
            message = "Could not start " + executablePath + ": " + ex.Message;
            return false;
        }
    }

    public bool TrySetPriority(string executableName, GamePriority priority, out string message)
    {
        var name = PathTools.FileNameWithoutExtension(executableName);
        Process[] processes;
        try
        {
            processes = Process.GetProcessesByName(name);
        }
        catch (Exception ex)
        {
            message = "Could not list " + name + ": " + ex.Message;
            return false;
        }

        if (processes.Length == 0)
        {
            message = name + " is not running. Priority is applied while the game runs.";
            return false;
        }

        var priorityClass = priority switch
        {
            GamePriority.High => ProcessPriorityClass.High,
            GamePriority.AboveNormal => ProcessPriorityClass.AboveNormal,
            _ => ProcessPriorityClass.Normal
        };

        foreach (var process in processes)
        {
            using (process)
            {
                try
                {
                    process.PriorityClass = priorityClass;
                }
                catch (Exception ex)
                {
                    message = "Could not set priority for " + name + ": " + ex.Message;
                    return false;
                }
            }
        }

        message = $"{name} set to {priority} priority.";
        return true;
    }
}

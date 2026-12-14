using System.Diagnostics;
using System.Runtime.InteropServices;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

/// <summary>
/// Empties working sets of user processes. This is experimental and may not improve FPS.
/// Windows services and protected processes are never touched.
/// </summary>
public sealed class RamCleanupService : IRamCleanupService
{
    private const string ProtectedNames = "system,registry,smss,csrss,wininit,winlogon,services,lsass,dwm,explorer,svchost,spoolsv,audiodg,fontdrvhost,sihost,taskhostw,ctfmon,msmpeng,boostforge";

    public int Clean(out string message)
    {
        var trimmed = 0;
        var skipped = 0;

        foreach (var process in Process.GetProcesses())
        {
            try
            {
                var name = process.ProcessName.ToLowerInvariant();
                if (ProtectedNames.Contains(name))
                {
                    skipped++;
                    continue;
                }

                if (EmptyWorkingSet(process.Handle))
                {
                    trimmed++;
                }
            }
            catch (Exception)
            {
                // Process may have exited or access denied. Skip silently.
            }
            finally
            {
                process.Dispose();
            }
        }

        message = $"Emptied working sets of {trimmed} process(es). {skipped} protected process(es) skipped.";
        return trimmed;
    }

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr hProcess);
}
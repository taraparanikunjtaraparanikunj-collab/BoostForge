using System.Diagnostics;
using System.Runtime.InteropServices;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

public sealed class SystemMonitorService : ISystemMonitor, IDisposable
{
    private const string TemperatureNote =
        "Temperatures are not shown. Reading CPU or GPU temperature needs a kernel driver, and BoostForge installs no drivers.";

    private readonly PerformanceCounter? _cpu;
    private readonly GpuLoadSampler _gpu = new();
    private readonly Dictionary<int, TimeSpan> _previousCpu = new();
    private DateTime _lastSampleUtc = DateTime.UtcNow;

    public SystemMonitorService()
    {
        try
        {
            _cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total", readOnly: true);
            _cpu.NextValue();
        }
        catch (Exception)
        {
            _cpu = null;
        }
    }

    public SystemSnapshot Sample()
    {
        var cpuPercent = 0.0;
        try
        {
            if (_cpu is not null)
            {
                cpuPercent = Math.Clamp(_cpu.NextValue(), 0, 100);
            }
        }
        catch (Exception)
        {
        }

        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        var memoryOk = GlobalMemoryStatusEx(ref memory);
        var totalMb = memoryOk ? memory.TotalPhysical / 1048576.0 : 0;
        var freeMb = memoryOk ? memory.AvailablePhysical / 1048576.0 : 0;

        var gpuPercent = _gpu.Sample(out var gpuNote);

        var now = DateTime.UtcNow;
        var elapsed = (now - _lastSampleUtc).TotalSeconds;
        if (elapsed < 0.2)
        {
            elapsed = 1;
        }

        var usages = new List<ProcessUsage>();
        var currentCpu = new Dictionary<int, TimeSpan>();
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                var cpuTime = process.TotalProcessorTime;
                var memoryMb = process.WorkingSet64 / 1048576.0;
                var processCpu = 0.0;
                if (_previousCpu.TryGetValue(process.Id, out var previous))
                {
                    processCpu = Math.Clamp(
                        (cpuTime - previous).TotalSeconds / elapsed / Environment.ProcessorCount * 100,
                        0,
                        100);
                }

                currentCpu[process.Id] = cpuTime;
                usages.Add(new ProcessUsage
                {
                    Name = process.ProcessName,
                    ProcessId = process.Id,
                    CpuPercent = Math.Round(processCpu, 1),
                    MemoryMb = Math.Round(memoryMb, 1)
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

        _previousCpu.Clear();
        foreach (var pair in currentCpu)
        {
            _previousCpu[pair.Key] = pair.Value;
        }

        _lastSampleUtc = now;

        return new SystemSnapshot
        {
            CpuPercent = Math.Round(cpuPercent, 1),
            GpuPercent = gpuPercent,
            GpuNote = gpuNote,
            TotalRamMb = Math.Round(totalMb, 0),
            FreeRamMb = Math.Round(freeMb, 0),
            ProcessCount = usages.Count,
            TopCpu = usages.OrderByDescending(u => u.CpuPercent).Take(5).ToList(),
            TopMemory = usages.OrderByDescending(u => u.MemoryMb).Take(5).ToList(),
            TemperatureNote = TemperatureNote
        };
    }

    public void Dispose() => _cpu?.Dispose();

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);
}

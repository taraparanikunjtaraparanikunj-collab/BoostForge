using System.Diagnostics;

namespace BoostForge.App.Services;

/// <summary>
/// Reads the Windows "GPU Engine" performance counters and reports the busiest 3D engine.
/// No driver, no vendor library. When the counters are missing the value is null.
/// </summary>
internal sealed class GpuLoadSampler
{
    private string[] _instances = Array.Empty<string>();
    private string? _counterName;
    private DateTime _lastRefreshUtc = DateTime.MinValue;

    public double? Sample(out string note)
    {
        note = string.Empty;
        try
        {
            if (_instances.Length == 0 || DateTime.UtcNow - _lastRefreshUtc > TimeSpan.FromSeconds(30))
            {
                Refresh();
            }

            if (_instances.Length == 0 || _counterName is null)
            {
                note = "GPU counters are not available on this PC. GPU load is not shown.";
                return null;
            }

            var busiest = 0.0;
            var seen = false;
            foreach (var instance in _instances)
            {
                try
                {
                    using var counter = new PerformanceCounter("GPU Engine", _counterName, instance, readOnly: true);
                    var value = counter.NextValue();
                    if (value > 0)
                    {
                        seen = true;
                        busiest = Math.Max(busiest, value);
                    }
                }
                catch (Exception)
                {
                }
            }

            if (!seen && _instances.Length == 0)
            {
                note = "GPU counters are not available on this PC.";
                return null;
            }

            note = "Peak 3D engine utilization, from Windows GPU Engine counters.";
            return Math.Round(Math.Clamp(busiest, 0, 100), 1);
        }
        catch (Exception ex)
        {
            note = "GPU load is not available: " + ex.Message;
            return null;
        }
    }

    private void Refresh()
    {
        _lastRefreshUtc = DateTime.UtcNow;
        try
        {
            var category = new PerformanceCounterCategory("GPU Engine");
            _instances = category.GetInstanceNames()
                .Where(name => name.Contains("engtype_3D", StringComparison.OrdinalIgnoreCase))
                .ToArray();

            _counterName = null;
            if (_instances.Length == 0)
            {
                return;
            }

            _counterName = category.GetCounters(_instances[0])
                .Select(c => c.CounterName)
                .FirstOrDefault(name => name.Contains("Utiliz", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception)
        {
            _instances = Array.Empty<string>();
            _counterName = null;
        }
    }
}

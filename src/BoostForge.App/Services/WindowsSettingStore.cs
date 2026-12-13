using BoostForge.Core.Changes;
using BoostForge.Core.Network;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

/// <summary>
/// One store for every reversible setting, so the core engine stays free of Windows calls.
/// Targets: "reg:...", "plan:active", "dns:&lt;adapter&gt;".
/// </summary>
public sealed class WindowsSettingStore : ISettingStore
{
    private readonly RegistrySettingStore _registry;
    private readonly PowerPlanService _power;
    private readonly DnsService _dns;

    public WindowsSettingStore(RegistrySettingStore registry, PowerPlanService power, DnsService dns)
    {
        _registry = registry;
        _power = power;
        _dns = dns;
    }

    public SettingValue Read(string target)
    {
        if (target.StartsWith("reg:", StringComparison.OrdinalIgnoreCase))
        {
            return _registry.Read(target);
        }

        if (target.Equals(BoostPlanFactory.PowerPlanTarget, StringComparison.OrdinalIgnoreCase))
        {
            var planId = _power.GetActivePlanId();
            return planId is null
                ? new SettingValue(false, null, "string")
                : new SettingValue(true, planId, "string");
        }

        if (target.StartsWith("dns:", StringComparison.OrdinalIgnoreCase))
        {
            var servers = _dns.GetServers(target[4..]);
            return servers.Length == 0
                ? new SettingValue(false, null, "string")
                : new SettingValue(true, DnsPresets.Format(servers), "string");
        }

        throw new NotSupportedException($"Unknown setting target: {target}");
    }

    public void Write(string target, string value, string? kind)
    {
        if (target.StartsWith("reg:", StringComparison.OrdinalIgnoreCase))
        {
            _registry.Write(target, value, kind);
            return;
        }

        if (target.Equals(BoostPlanFactory.PowerPlanTarget, StringComparison.OrdinalIgnoreCase))
        {
            _power.SetActivePlan(value);
            return;
        }

        if (target.StartsWith("dns:", StringComparison.OrdinalIgnoreCase))
        {
            _dns.SetServers(target[4..], value);
            return;
        }

        throw new NotSupportedException($"Unknown setting target: {target}");
    }

    public void Delete(string target)
    {
        if (target.StartsWith("reg:", StringComparison.OrdinalIgnoreCase))
        {
            _registry.Delete(target);
            return;
        }

        if (target.StartsWith("dns:", StringComparison.OrdinalIgnoreCase))
        {
            _dns.SetServers(target[4..], string.Empty);
            return;
        }

        throw new NotSupportedException($"Cannot remove this setting: {target}");
    }
}

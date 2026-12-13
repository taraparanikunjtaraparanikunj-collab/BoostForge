using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using BoostForge.Core.Network;

namespace BoostForge.App.Services;

public sealed record AdapterInfo(
    string Id,
    string Description,
    bool IsUp,
    bool HasGateway,
    IReadOnlyList<string> Servers);

/// <summary>IPv4 DNS only. Names come from NetworkInterface.Name, the same name netsh uses.</summary>
public sealed class DnsService
{
    public const string PrimaryAdapter = "primary";

    public IReadOnlyList<AdapterInfo> GetAdapters()
    {
        var adapters = new List<AdapterInfo>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            try
            {
                var properties = nic.GetIPProperties();
                var hasGateway = properties.GatewayAddresses.Any(g =>
                    g.Address is not null &&
                    !g.Address.Equals(IPAddress.Any) &&
                    !g.Address.Equals(IPAddress.IPv6Any));

                var servers = properties.DnsAddresses
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.ToString())
                    .ToList();

                adapters.Add(new AdapterInfo(
                    nic.Name,
                    nic.Description,
                    nic.OperationalStatus == OperationalStatus.Up,
                    hasGateway,
                    servers));
            }
            catch (Exception)
            {
                // An adapter can disappear while it is read.
            }
        }

        return adapters;
    }

    public AdapterInfo? GetPrimaryAdapter() =>
        GetAdapters().FirstOrDefault(a => a.IsUp && a.HasGateway) ??
        GetAdapters().FirstOrDefault(a => a.IsUp);

    public string ResolveAdapterId(string adapterId) =>
        adapterId.Equals(PrimaryAdapter, StringComparison.OrdinalIgnoreCase)
            ? GetPrimaryAdapter()?.Id ?? throw new InvalidOperationException("No active network adapter found.")
            : adapterId;

    public string[] GetServers(string adapterId)
    {
        var id = ResolveAdapterId(adapterId);
        var adapter = GetAdapters().FirstOrDefault(a =>
            string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));
        return adapter?.Servers.ToArray() ?? Array.Empty<string>();
    }

    public string DescribeCurrent(string adapterId)
    {
        try
        {
            var adapter = GetAdapters().FirstOrDefault(a =>
                string.Equals(a.Id, ResolveAdapterId(adapterId), StringComparison.OrdinalIgnoreCase));
            if (adapter is null)
            {
                return "No active adapter.";
            }

            var servers = adapter.Servers.Count == 0 ? "automatic (DHCP)" : DnsPresets.Format(adapter.Servers);
            return $"{adapter.Id}: {servers}";
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public void SetServers(string adapterId, string value)
    {
        var id = ResolveAdapterId(adapterId);
        var servers = DnsPresets.Parse(value);
        var quoted = "\"" + id.Replace("\"", string.Empty) + "\"";

        if (servers.Length == 0)
        {
            Run("interface ipv4 set dnsservers name=" + quoted + " source=dhcp");
            return;
        }

        Run($"interface ipv4 set dnsservers name={quoted} static {servers[0]} primary validate=no");
        for (var i = 1; i < servers.Length; i++)
        {
            Run($"interface ipv4 add dnsservers name={quoted} {servers[i]} index={i + 1} validate=no");
        }
    }

    private static void Run(string netshArguments)
    {
        var (exitCode, output) = CommandRunner.Run("netsh", netshArguments, 30000);
        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"netsh {netshArguments} failed ({exitCode}). {CommandRunner.FirstLine(output)}");
        }
    }
}

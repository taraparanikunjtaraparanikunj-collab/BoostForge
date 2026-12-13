using System.Net.NetworkInformation;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

public sealed class NetworkProbe : INetworkProbe
{
    public async Task<ProbeResult> ProbeAsync(string host, int timeoutMs, CancellationToken cancellationToken)
    {
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeoutMs).WaitAsync(cancellationToken);
            return reply.Status == IPStatus.Success
                ? new ProbeResult(true, reply.RoundtripTime, string.Empty)
                : new ProbeResult(false, 0, reply.Status.ToString());
        }
        catch (OperationCanceledException)
        {
            return new ProbeResult(false, 0, "cancelled");
        }
        catch (Exception ex)
        {
            return new ProbeResult(false, 0, ex.Message);
        }
    }
}

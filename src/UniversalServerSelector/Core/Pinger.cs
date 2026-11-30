using System.Net.NetworkInformation;

namespace UniversalServerSelector.Core;

public static class Pinger
{
    /// <summary>Best round trip in ms to the region's ping hosts, or null if none answered.</summary>
    public static async Task<long?> PingAsync(Pop pop, int timeoutMs = 1000)
    {
        var hosts = pop.PingHosts.Take(3).ToList();
        if (hosts.Count == 0) return null;

        var replies = await Task.WhenAll(hosts.Select(async host =>
        {
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(host, timeoutMs);
                return reply.Status == IPStatus.Success ? reply.RoundtripTime : (long?)null;
            }
            catch (PingException)
            {
                return null; // treated as no answer
            }
        }));
        return replies.Where(r => r is not null).Min();
    }
}

using System.Net.NetworkInformation;

namespace UniversalServerSelector.Core;

public static class Pinger
{
    /// <summary>Best round trip in ms to the region's relays, or null if none answered.</summary>
    public static async Task<long?> PingAsync(Pop pop, int timeoutMs = 1000)
    {
        long? best = null;
        foreach (var ip in pop.RelayIps.Take(2))
        {
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(ip, timeoutMs);
                if (reply.Status == IPStatus.Success && (best is null || reply.RoundtripTime < best))
                    best = reply.RoundtripTime;
            }
            catch (PingException)
            {
                // Treated as no answer.
            }
        }
        return best;
    }
}

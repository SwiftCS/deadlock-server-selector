namespace UniversalServerSelector.Core;

/// <summary>
/// One server region of a game. For Steam games it is a Steam Datagram Relay point of presence
/// (from GetSDRConfig); for Overwatch it is a data center built from published IP ranges.
/// </summary>
/// <param name="RelayIps">The addresses a block rule covers: single IPs (Steam relays) or CIDR ranges.</param>
public sealed record Pop(
    string Code,
    string Description,
    double Longitude,
    double Latitude,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<string> RelayIps)
{
    /// <summary>Hosts to ping for this region; defaults to the first two relay IPs.</summary>
    public IReadOnlyList<string>? PingTargets { get; init; }

    /// <summary>Second half of the card's subtitle; defaults to "N relays".</summary>
    public string? Detail { get; init; }

    public IReadOnlyList<string> PingHosts => PingTargets ?? RelayIps.Take(2).ToList();

    public ServerRegion ServerRegion => RegionCatalog.Classify(this);

    public string CodeLabel => Aliases.Count == 0 ? Code : $"{Code} ({string.Join(", ", Aliases)})";
}

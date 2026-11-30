namespace UniversalServerSelector.Core;

/// <summary>
/// A Steam Datagram Relay point of presence (a Valve data center region),
/// as listed by Steam's GetSDRConfig for Deadlock.
/// </summary>
public sealed record Pop(
    string Code,
    string Description,
    double Longitude,
    double Latitude,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<string> RelayIps)
{
    public ServerRegion ServerRegion => RegionCatalog.Classify(this);

    public string CodeLabel => Aliases.Count == 0 ? Code : $"{Code} ({string.Join(", ", Aliases)})";
}

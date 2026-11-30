namespace UniversalServerSelector.Core;

public enum ServerRegion
{
    Europe,
    MiddleEast,
    Africa,
    Asia,
    Oceania,
    NorthAmerica,
    SouthAmerica,
}

public static class RegionCatalog
{
    // Steam names regions like "Frankfurt (Germany)" or "Singapore". The country is the
    // most reliable signal: some entries have latitude and longitude swapped.
    private static readonly Dictionary<string, ServerRegion> Countries = new(StringComparer.OrdinalIgnoreCase)
    {
        // Europe
        ["Netherlands"] = ServerRegion.Europe, ["Germany"] = ServerRegion.Europe, ["Finland"] = ServerRegion.Europe,
        ["England"] = ServerRegion.Europe, ["United Kingdom"] = ServerRegion.Europe, ["UK"] = ServerRegion.Europe,
        ["Spain"] = ServerRegion.Europe, ["France"] = ServerRegion.Europe, ["Sweden"] = ServerRegion.Europe,
        ["Austria"] = ServerRegion.Europe, ["Poland"] = ServerRegion.Europe, ["Italy"] = ServerRegion.Europe,
        ["Ireland"] = ServerRegion.Europe, ["Norway"] = ServerRegion.Europe, ["Denmark"] = ServerRegion.Europe,
        ["Belgium"] = ServerRegion.Europe, ["Switzerland"] = ServerRegion.Europe, ["Portugal"] = ServerRegion.Europe,
        ["Romania"] = ServerRegion.Europe, ["Czech Republic"] = ServerRegion.Europe, ["Czechia"] = ServerRegion.Europe,
        ["Luxembourg"] = ServerRegion.Europe, ["Bulgaria"] = ServerRegion.Europe, ["Hungary"] = ServerRegion.Europe,
        // Middle East
        ["United Arab Emirates"] = ServerRegion.MiddleEast, ["UAE"] = ServerRegion.MiddleEast,
        ["Bahrain"] = ServerRegion.MiddleEast, ["Saudi Arabia"] = ServerRegion.MiddleEast, ["Qatar"] = ServerRegion.MiddleEast,
        ["Kuwait"] = ServerRegion.MiddleEast, ["Oman"] = ServerRegion.MiddleEast, ["Israel"] = ServerRegion.MiddleEast,
        // Africa
        ["South Africa"] = ServerRegion.Africa, ["Egypt"] = ServerRegion.Africa, ["Nigeria"] = ServerRegion.Africa, ["Kenya"] = ServerRegion.Africa,
        // Asia
        ["India"] = ServerRegion.Asia, ["Japan"] = ServerRegion.Asia, ["South Korea"] = ServerRegion.Asia, ["Korea"] = ServerRegion.Asia,
        ["China"] = ServerRegion.Asia, ["Hong Kong"] = ServerRegion.Asia, ["Singapore"] = ServerRegion.Asia, ["Taiwan"] = ServerRegion.Asia,
        ["Philippines"] = ServerRegion.Asia, ["Indonesia"] = ServerRegion.Asia, ["Thailand"] = ServerRegion.Asia,
        ["Malaysia"] = ServerRegion.Asia, ["Vietnam"] = ServerRegion.Asia,
        // Oceania
        ["Australia"] = ServerRegion.Oceania, ["New Zealand"] = ServerRegion.Oceania, ["Guam"] = ServerRegion.Oceania,
        // Americas (US states are left to coordinates; "Georgia" is also a country)
        ["Canada"] = ServerRegion.NorthAmerica, ["Mexico"] = ServerRegion.NorthAmerica,
        ["Brazil"] = ServerRegion.SouthAmerica, ["Argentina"] = ServerRegion.SouthAmerica, ["Peru"] = ServerRegion.SouthAmerica,
        ["Chile"] = ServerRegion.SouthAmerica, ["Colombia"] = ServerRegion.SouthAmerica,
    };

    public static string DisplayName(ServerRegion region) => region switch
    {
        ServerRegion.Europe => "Europe",
        ServerRegion.MiddleEast => "Middle East",
        ServerRegion.Africa => "Africa",
        ServerRegion.Asia => "Asia",
        ServerRegion.Oceania => "Oceania",
        ServerRegion.NorthAmerica => "North America",
        ServerRegion.SouthAmerica => "South America",
        _ => region.ToString(),
    };

    public static ServerRegion Classify(Pop pop)
    {
        var desc = pop.Description.Trim();
        var open = desc.LastIndexOf('(');
        var close = desc.LastIndexOf(')');
        var country = open >= 0 && close > open ? desc[(open + 1)..close].Trim() : desc;
        if (Countries.TryGetValue(country, out var region))
            return region;

        // Fallback for anything new: Steam gives [longitude, latitude].
        double lon = pop.Longitude, lat = pop.Latitude;
        if (lon < -30)
            return lat >= 13 ? ServerRegion.NorthAmerica : ServerRegion.SouthAmerica;
        if (lon > 110 && lat < -10)
            return ServerRegion.Oceania;
        if (lon >= 34 && lon < 61 && lat >= 12 && lat < 42)
            return ServerRegion.MiddleEast;
        if (lon >= -30 && lon < 61)
            return lat >= 35 ? ServerRegion.Europe : ServerRegion.Africa;
        return ServerRegion.Asia;
    }
}

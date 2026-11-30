using System.IO;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace UniversalServerSelector.Core;

/// <summary>
/// Blocks regions by adding outbound Windows Firewall rules for their relay IPs.
/// When Deadlock can't reach a region's relays it can't measure a ping there,
/// so matchmaking won't put you on servers in that region.
/// Rules can apply to every program or only to deadlock.exe.
/// Every rule this app makes is in one firewall group, so it only ever touches its own rules.
/// </summary>
[SupportedOSPlatform("windows")]
public static class FirewallManager
{
    public const string Group = "Universal Server Selector";
    private const string NamePrefix = "Universal Server Selector - ";

    // Rules made before the rename (v0.4.x). They are still read and removed, and Apply replaces them.
    private const string LegacyGroup = "Deadlock Server Selector";
    private const string LegacyNamePrefix = "Deadlock Server Selector - ";

    private static bool IsOurGroup(string? grouping) => grouping == Group || grouping == LegacyGroup;

    /// <summary>The region code from one of our rule names, or null if the rule isn't ours.</summary>
    private static string? RegionCode(string? grouping, string? name)
    {
        if (name is null) return null;
        if (grouping == Group && name.StartsWith(NamePrefix, StringComparison.Ordinal)) return name[NamePrefix.Length..];
        if (grouping == LegacyGroup && name.StartsWith(LegacyNamePrefix, StringComparison.Ordinal)) return name[LegacyNamePrefix.Length..];
        return null;
    }

    // NET_FW_* constants from the Windows Firewall API.
    private const int DirectionOut = 2;
    private const int ActionBlock = 0;
    private const int ProtocolAny = 256;
    private const int ProfilesAll = 0x7FFFFFFF;

    /// <summary>One of our rules: the IPs it blocks and the program it is limited to (null = all programs).</summary>
    public sealed record BlockRule(HashSet<string> Ips, string? Program);

    public static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static dynamic CreateCom(string progId) =>
        Activator.CreateInstance(Type.GetTypeFromProgID(progId, throwOnError: true)!)!;

    /// <summary>Region code -> our rule for it.</summary>
    public static Dictionary<string, BlockRule> GetBlocked()
    {
        var result = new Dictionary<string, BlockRule>(StringComparer.OrdinalIgnoreCase);
        dynamic policy = CreateCom("HNetCfg.FwPolicy2");
        foreach (dynamic rule in policy.Rules)
        {
            string? grouping = rule.Grouping;
            string? name = rule.Name;
            if (RegionCode(grouping, name) is not { } code)
                continue;

            string? addresses = rule.RemoteAddresses;
            string? program = rule.ApplicationName;
            result[code] = new BlockRule(ParseAddresses(addresses), string.IsNullOrWhiteSpace(program) ? null : program);
        }
        return result;
    }

    /// <summary>
    /// Replaces all of this app's rules with one block rule per given region.
    /// With a program path the rules only apply to that program.
    /// </summary>
    public static void SetBlocked(IEnumerable<Pop> regions, string? program)
    {
        dynamic policy = CreateCom("HNetCfg.FwPolicy2");
        RemoveOurRules(policy);

        foreach (var pop in regions)
        {
            dynamic rule = CreateCom("HNetCfg.FWRule");
            rule.Name = NamePrefix + pop.Code;
            rule.Description = $"Blocks Steam relays in {pop.Description} so Deadlock matchmaking skips this region. Remove it with Universal Server Selector (Unblock all).";
            rule.Grouping = Group;
            if (program is not null)
                rule.ApplicationName = program;
            rule.Protocol = ProtocolAny;
            rule.RemoteAddresses = string.Join(",", pop.RelayIps);
            rule.Direction = DirectionOut;
            rule.Action = ActionBlock;
            rule.Profiles = ProfilesAll;
            rule.Enabled = true;
            policy.Rules.Add(rule);
        }
    }

    /// <summary>True when two program paths (or "all programs" nulls) mean the same thing.</summary>
    public static bool SameProgram(string? a, string? b)
    {
        if (a is null || b is null) return a is null && b is null;
        return string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

        static string Normalize(string path)
        {
            try { return Path.GetFullPath(Environment.ExpandEnvironmentVariables(path)); }
            catch (Exception) { return path; }
        }
    }

    private static void RemoveOurRules(dynamic policy)
    {
        var names = new List<string>();
        foreach (dynamic rule in policy.Rules)
        {
            string? grouping = rule.Grouping;
            if (IsOurGroup(grouping))
                names.Add((string)rule.Name);
        }

        // Remove takes a name and drops one matching rule per call, so duplicates are each removed.
        foreach (var name in names)
            policy.Rules.Remove(name);
    }

    /// <summary>Windows stores "1.2.3.4/255.255.255.255,..."; normalise to plain IPs.</summary>
    private static HashSet<string> ParseAddresses(string? addresses)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(addresses))
            return set;

        foreach (var part in addresses.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var slash = part.IndexOf('/');
            var ip = slash >= 0 ? part[..slash] : part;
            if (slash < 0 || part[(slash + 1)..] is "255.255.255.255" or "32")
                set.Add(ip);
            else
                set.Add(part);
        }
        return set;
    }
}

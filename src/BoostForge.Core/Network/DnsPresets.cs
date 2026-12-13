namespace BoostForge.Core.Network;

/// <summary>Public resolvers a user can pick. Only these presets are ever written.</summary>
public static class DnsPresets
{
    public const string KeepMode = "Keep";

    private static readonly Dictionary<string, string[]> Presets = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Cloudflare"] = new[] { "1.1.1.1", "1.0.0.1" },
        ["Google"] = new[] { "8.8.8.8", "8.8.4.4" },
        ["Quad9"] = new[] { "9.9.9.9", "149.112.112.112" }
    };

    public static IReadOnlyList<string> Modes =>
        new[] { KeepMode }.Concat(Presets.Keys).ToList();

    public static string[]? GetServers(string? mode)
    {
        if (string.IsNullOrWhiteSpace(mode) || mode.Equals(KeepMode, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Presets.TryGetValue(mode, out var servers) ? servers : null;
    }

    public static string Format(IEnumerable<string> servers) => string.Join(",", servers);

    public static string[] Parse(string? value) => string.IsNullOrWhiteSpace(value)
        ? Array.Empty<string>()
        : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

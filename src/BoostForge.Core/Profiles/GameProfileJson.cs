using System.Text.Json;
using BoostForge.Core.Models;
using BoostForge.Core.State;

namespace BoostForge.Core.Profiles;

/// <summary>Profiles are stored inside state.json; these helpers keep the JSON stable and testable.</summary>
public static class GameProfileJson
{
    public static string Serialize(IEnumerable<GameProfile> profiles) =>
        JsonSerializer.Serialize(profiles.ToList(), JsonOptions.Create());

    public static List<GameProfile> Deserialize(string json) =>
        JsonSerializer.Deserialize<List<GameProfile>>(json, JsonOptions.Create()) ?? new List<GameProfile>();

    public static GameProfile? FindByExecutable(IEnumerable<GameProfile> profiles, string executablePath) =>
        profiles.FirstOrDefault(p =>
            string.Equals(p.ExecutablePath, executablePath, StringComparison.OrdinalIgnoreCase));
}

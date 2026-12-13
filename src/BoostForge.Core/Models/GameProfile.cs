using System.Text.Json.Serialization;
using BoostForge.Core.Services;

namespace BoostForge.Core.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum GamePriority
{
    Normal,
    AboveNormal,
    High
}

public sealed class GameProfile
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string ExecutablePath { get; set; } = string.Empty;
    public string Launcher { get; set; } = "Manual";
    public bool BoostOnLaunch { get; set; }
    public List<string> BackgroundApps { get; set; } = new();
    public GamePriority Priority { get; set; } = GamePriority.High;
    public bool AutoRestartOnCrash { get; set; }

    [JsonIgnore]
    public string ProcessName => PathTools.FileNameWithoutExtension(ExecutablePath);

    public GameProfile Copy() => new()
    {
        Id = Id,
        Name = Name,
        ExecutablePath = ExecutablePath,
        Launcher = Launcher,
        BoostOnLaunch = BoostOnLaunch,
        BackgroundApps = new List<string>(BackgroundApps),
        Priority = Priority,
        AutoRestartOnCrash = AutoRestartOnCrash
    };

    public static GameProfile FromDiscovered(DiscoveredGame game) => new()
    {
        Name = game.Name,
        ExecutablePath = game.ExecutablePath,
        Launcher = game.Launcher,
        Priority = GamePriority.High
    };
}

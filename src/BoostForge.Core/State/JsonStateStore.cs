using System.Text.Json;
using System.Text.Json.Serialization;
using BoostForge.Core.Services;

namespace BoostForge.Core.State;

public interface IStateStore
{
    string Path { get; }
    BoostForge.Core.Models.BoostState Load();
    void Save(BoostForge.Core.Models.BoostState state);
}

public static class BoostForgePaths
{
    public static string Root { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "BoostForge");

    public static string StateFile => System.IO.Path.Combine(Root, "state.json");

    public static string LogFile => System.IO.Path.Combine(Root, "boostforge.log");

    public static string CrashFolder => System.IO.Path.Combine(Root, "crashes");
}

public static class JsonOptions
{
    public static JsonSerializerOptions Create() => new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };
}

/// <summary>
/// state.json holds every saved old value. Load is defensive: a damaged file is
/// kept as state.json.corrupt-&lt;time&gt; and a fresh state is returned, so the app starts.
/// </summary>
public sealed class JsonStateStore : IStateStore
{
    private readonly IAppLogger _log;
    private readonly object _gate = new();

    public JsonStateStore(string path, IAppLogger log)
    {
        Path = path;
        _log = log;
    }

    public string Path { get; }

    public BoostForge.Core.Models.BoostState Load()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(Path))
                {
                    return new BoostForge.Core.Models.BoostState();
                }

                var json = File.ReadAllText(Path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return new BoostForge.Core.Models.BoostState();
                }

                return JsonSerializer.Deserialize<BoostForge.Core.Models.BoostState>(json, JsonOptions.Create())
                       ?? new BoostForge.Core.Models.BoostState();
            }
            catch (JsonException ex)
            {
                _log.Error($"state.json is not valid JSON, starting with empty state: {ex.Message}");
                TryKeepCorruptFile();
                return new BoostForge.Core.Models.BoostState();
            }
            catch (IOException ex)
            {
                _log.Error($"state.json could not be read: {ex.Message}");
                return new BoostForge.Core.Models.BoostState();
            }
        }
    }

    public void Save(BoostForge.Core.Models.BoostState state)
    {
        lock (_gate)
        {
            var directory = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(state, JsonOptions.Create());
            var temp = Path + ".tmp";
            File.WriteAllText(temp, json);
            File.Move(temp, Path, overwrite: true);
        }
    }

    private void TryKeepCorruptFile()
    {
        try
        {
            File.Move(Path, $"{Path}.corrupt-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}", overwrite: true);
        }
        catch (IOException)
        {
        }
    }
}

namespace BoostForge.Core.Services;

/// <summary>In-memory store for tests and for a dry preview of a boost plan.</summary>
public sealed class InMemorySettingStore : ISettingStore
{
    private sealed record Stored(string Value, string? Kind);

    private readonly Dictionary<string, Stored> _values = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>When true, writes throw so failure handling can be tested.</summary>
    public bool FailWrites { get; set; }

    public void Seed(string target, string value, string? kind = null) =>
        _values[target] = new Stored(value, kind);

    public SettingValue Read(string target) =>
        _values.TryGetValue(target, out var stored)
            ? new SettingValue(true, stored.Value, stored.Kind)
            : new SettingValue(false, null, null);

    public void Write(string target, string value, string? kind)
    {
        if (FailWrites)
        {
            throw new IOException("Write blocked by the in-memory store.");
        }

        _values[target] = new Stored(value, kind);
    }

    public void Delete(string target) => _values.Remove(target);

    public IReadOnlyDictionary<string, string> RawValues => _values.ToDictionary(
        pair => pair.Key,
        pair => pair.Value.Value,
        StringComparer.OrdinalIgnoreCase);
}

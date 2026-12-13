using System.Globalization;
using Microsoft.Win32;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

/// <summary>
/// Writes and reads single registry values under a saved target,
/// for example "reg:HKCU\System\GameConfigStore|GameDVR_Enabled".
/// </summary>
public sealed class RegistrySettingStore
{
    public SettingValue Read(string target)
    {
        var (hive, subKey, valueName) = Parse(target);
        using var baseKey = OpenBaseKey(hive);
        using var key = baseKey.OpenSubKey(subKey, writable: false);
        if (key is null)
        {
            return new SettingValue(false, null, null);
        }

        var value = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value is null)
        {
            return new SettingValue(false, null, null);
        }

        var kind = key.GetValueKind(valueName) switch
        {
            RegistryValueKind.DWord => "dword",
            RegistryValueKind.QWord => "qword",
            RegistryValueKind.ExpandString => "expandstring",
            RegistryValueKind.Binary => "binary",
            _ => "string"
        };

        var text = value switch
        {
            int number => number.ToString(CultureInfo.InvariantCulture),
            long number => number.ToString(CultureInfo.InvariantCulture),
            string stringValue => stringValue,
            byte[] bytes => Convert.ToHexString(bytes),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };

        return new SettingValue(true, text, kind);
    }

    public void Write(string target, string value, string? kind)
    {
        var (hive, subKey, valueName) = Parse(target);
        using var baseKey = OpenBaseKey(hive);
        using var key = baseKey.CreateSubKey(subKey, writable: true)
                        ?? throw new InvalidOperationException($"Could not open HKEY_{hive}\\{subKey} for writing.");

        switch (kind)
        {
            case "dword":
                key.SetValue(valueName, int.Parse(value, CultureInfo.InvariantCulture), RegistryValueKind.DWord);
                break;
            case "qword":
                key.SetValue(valueName, long.Parse(value, CultureInfo.InvariantCulture), RegistryValueKind.QWord);
                break;
            case "expandstring":
                key.SetValue(valueName, value, RegistryValueKind.ExpandString);
                break;
            case "binary":
                key.SetValue(valueName, Convert.FromHexString(value), RegistryValueKind.Binary);
                break;
            default:
                key.SetValue(valueName, value, RegistryValueKind.String);
                break;
        }
    }

    public void Delete(string target)
    {
        var (hive, subKey, valueName) = Parse(target);
        using var baseKey = OpenBaseKey(hive);
        using var key = baseKey.OpenSubKey(subKey, writable: true);
        key?.DeleteValue(valueName, throwOnMissingValue: false);
    }

    private static RegistryKey OpenBaseKey(string hive) => hive.ToUpperInvariant() switch
    {
        "HKCU" or "HKEY_CURRENT_USER" => Registry.CurrentUser,
        "HKLM" or "HKEY_LOCAL_MACHINE" => Registry.LocalMachine,
        _ => throw new NotSupportedException($"Registry hive not supported: {hive}")
    };

    private static (string Hive, string SubKey, string ValueName) Parse(string target)
    {
        if (!target.StartsWith("reg:", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException($"Not a registry target: {target}");
        }

        var body = target[4..];
        var separator = body.LastIndexOf('|');
        if (separator <= 0 || separator == body.Length - 1)
        {
            throw new NotSupportedException($"Registry target needs a value name: {target}");
        }

        var path = body[..separator];
        var valueName = body[(separator + 1)..];
        var slash = path.IndexOf('\\');
        if (slash <= 0)
        {
            throw new NotSupportedException($"Registry target needs a hive and a key: {target}");
        }

        return (path[..slash], path[(slash + 1)..], valueName);
    }
}

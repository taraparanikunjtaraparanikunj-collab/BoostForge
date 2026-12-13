namespace BoostForge.Core.Models;

/// <summary>
/// File name helpers that treat both \ and / as separators. This keeps the
/// library and its tests the same on Linux (CI) and Windows (the app).
/// </summary>
public static class PathTools
{
    public static string FileName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        var trimmed = path.TrimEnd('\\', '/');
        var index = trimmed.LastIndexOfAny(new[] { '\\', '/' });
        return index < 0 ? trimmed : trimmed[(index + 1)..];
    }

    public static string FileNameWithoutExtension(string? path)
    {
        var name = FileName(path);
        var dot = name.LastIndexOf('.');
        return dot <= 0 ? name : name[..dot];
    }
}

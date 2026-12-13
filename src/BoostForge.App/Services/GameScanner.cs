using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using BoostForge.Core.Models;
using BoostForge.Core.Services;

namespace BoostForge.App.Services;

/// <summary>Reads Steam library files and the Epic launcher list. Nothing is downloaded.</summary>
public sealed class GameScanner : IGameLibraryScanner
{
    private static readonly Regex PathPattern = new("\"path\"\\s+\"(.+?)\"", RegexOptions.Compiled);
    private static readonly Regex NamePattern = new("\"name\"\\s+\"(.+?)\"", RegexOptions.Compiled);
    private static readonly Regex InstallDirPattern = new("\"installdir\"\\s+\"(.+?)\"", RegexOptions.Compiled);

    public IReadOnlyList<DiscoveredGame> Scan()
    {
        var games = new List<DiscoveredGame>();
        TrySteam(games);
        TryEpic(games);
        return games
            .GroupBy(g => g.ExecutablePath, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(g => g.Name)
            .ToList();
    }

    private static void TrySteam(List<DiscoveredGame> games)
    {
        string? steamPath = null;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            steamPath = key?.GetValue("SteamPath") as string;
        }
        catch (Exception)
        {
        }

        if (string.IsNullOrWhiteSpace(steamPath) || !Directory.Exists(steamPath))
        {
            return;
        }

        var libraries = new List<string> { steamPath!.Replace('/', '\\') };
        var libraryFile = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
        try
        {
            if (File.Exists(libraryFile))
            {
                libraries.AddRange(PathPattern.Matches(File.ReadAllText(libraryFile))
                    .Select(match => match.Groups[1].Value.Replace("\\\\", "\\")));
            }
        }
        catch (Exception)
        {
        }

        foreach (var library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var steamApps = Path.Combine(library, "steamapps");
            if (!Directory.Exists(steamApps))
            {
                continue;
            }

            IEnumerable<string> manifests;
            try
            {
                manifests = Directory.EnumerateFiles(steamApps, "appmanifest_*.acf").ToList();
            }
            catch (Exception)
            {
                continue;
            }

            foreach (var manifest in manifests)
            {
                try
                {
                    var text = File.ReadAllText(manifest);
                    var name = NamePattern.Match(text);
                    var installDir = InstallDirPattern.Match(text);
                    if (!name.Success || !installDir.Success)
                    {
                        continue;
                    }

                    var folder = Path.Combine(steamApps, "common", installDir.Groups[1].Value);
                    var executable = FindExecutable(folder, installDir.Groups[1].Value);
                    if (executable is null)
                    {
                        continue;
                    }

                    games.Add(new DiscoveredGame
                    {
                        Name = name.Groups[1].Value,
                        ExecutablePath = executable,
                        Launcher = "Steam"
                    });
                }
                catch (Exception)
                {
                }
            }
        }
    }

    private static void TryEpic(List<DiscoveredGame> games)
    {
        var file = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "UnrealEngineLauncher", "LauncherInstalled.dat");

        if (!File.Exists(file))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(file));
            if (!document.RootElement.TryGetProperty("InstallationList", out var list))
            {
                return;
            }

            foreach (var item in list.EnumerateArray())
            {
                var location = item.TryGetProperty("InstallLocation", out var locationValue)
                    ? locationValue.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(location))
                {
                    continue;
                }

                var appName = item.TryGetProperty("AppName", out var nameValue) ? nameValue.GetString() : null;
                var hint = appName ?? PathTools.FileName(location);
                var executable = FindExecutable(location, hint);
                if (executable is null)
                {
                    continue;
                }

                games.Add(new DiscoveredGame
                {
                    Name = Humanize(hint),
                    ExecutablePath = executable,
                    Launcher = "Epic"
                });
            }
        }
        catch (Exception)
        {
        }
    }

    private static string? FindExecutable(string folder, string hint)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        var candidates = new List<string>();
        try
        {
            candidates.AddRange(Directory.EnumerateFiles(folder, "*.exe", SearchOption.TopDirectoryOnly));
            if (candidates.Count == 0)
            {
                candidates.AddRange(Directory.EnumerateFiles(folder, "*.exe", SearchOption.AllDirectories).Take(200));
            }
        }
        catch (Exception)
        {
            return null;
        }

        var usable = candidates.Where(path => !IsNoise(path)).ToList();
        if (usable.Count == 0)
        {
            return null;
        }

        var hintKey = Key(hint);
        var byHint = usable.FirstOrDefault(path =>
        {
            var fileKey = Key(PathTools.FileNameWithoutExtension(path));
            return hintKey.Length > 0 && fileKey.Length > 0 &&
                   (fileKey == hintKey || fileKey.Contains(hintKey) || hintKey.Contains(fileKey));
        });
        if (byHint is not null)
        {
            return byHint;
        }

        try
        {
            return usable.OrderByDescending(path => new FileInfo(path).Length).First();
        }
        catch (Exception)
        {
            return usable.First();
        }
    }

    private static bool IsNoise(string path)
    {
        var name = PathTools.FileNameWithoutExtension(path).ToLowerInvariant();
        return name.Contains("unins") || name.Contains("redist") || name.Contains("vcredist") ||
               name.Contains("dxsetup") || name.Contains("setup") || name.Contains("crash") ||
               name.Contains("launcher") || name.Contains("report") || name.Contains("benchmark") ||
               name.Contains("eac_") || name.Contains("battleye");
    }

    private static string Key(string text) =>
        new string(text.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static string Humanize(string text)
    {
        var cleaned = text.Replace('_', ' ').Replace('-', ' ').Trim();
        return cleaned.Length == 0 ? "Epic game" : cleaned;
    }
}

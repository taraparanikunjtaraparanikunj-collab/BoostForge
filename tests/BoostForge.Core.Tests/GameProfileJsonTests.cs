using BoostForge.Core.Models;
using BoostForge.Core.Profiles;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class GameProfileJsonTests
{
    [Fact]
    public void Profile_json_round_trips_every_field()
    {
        var profile = new GameProfile
        {
            Name = "Example Game",
            ExecutablePath = @"C:\Games\Example\example.exe",
            Launcher = "Steam",
            BoostOnLaunch = true,
            Priority = GamePriority.High,
            AutoRestartOnCrash = true,
            BackgroundApps = new List<string> { "Discord", "Chrome" }
        };

        var json = GameProfileJson.Serialize(new[] { profile });
        var loaded = GameProfileJson.Deserialize(json).Single();

        Assert.Equal(profile.Id, loaded.Id);
        Assert.Equal(profile.Name, loaded.Name);
        Assert.Equal(profile.ExecutablePath, loaded.ExecutablePath);
        Assert.Equal(profile.Launcher, loaded.Launcher);
        Assert.True(loaded.BoostOnLaunch);
        Assert.True(loaded.AutoRestartOnCrash);
        Assert.Equal(GamePriority.High, loaded.Priority);
        Assert.Equal(new[] { "Discord", "Chrome" }, loaded.BackgroundApps);
        Assert.Equal("example", loaded.ProcessName);
    }

    [Fact]
    public void Priority_is_saved_as_a_readable_name()
    {
        var json = GameProfileJson.Serialize(new[]
        {
            new GameProfile { Name = "G", Priority = GamePriority.AboveNormal }
        });

        Assert.Contains("\"AboveNormal\"", json);
    }

    [Fact]
    public void Copy_does_not_share_the_background_app_list()
    {
        var profile = new GameProfile { BackgroundApps = { "Discord" } };
        var copy = profile.Copy();
        copy.BackgroundApps.Add("Chrome");

        Assert.Single(profile.BackgroundApps);
        Assert.Equal(profile.Id, copy.Id);
    }

    [Fact]
    public void FindByExecutable_ignores_case()
    {
        var profiles = new[]
        {
            new GameProfile { ExecutablePath = @"C:\Games\A\a.exe" },
            new GameProfile { ExecutablePath = @"C:\Games\B\b.exe" }
        };

        var found = GameProfileJson.FindByExecutable(profiles, @"c:\games\a\A.EXE");

        Assert.NotNull(found);
        Assert.Equal(profiles[0].Id, found!.Id);
    }
}

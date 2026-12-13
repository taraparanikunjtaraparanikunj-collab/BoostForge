using BoostForge.Core.Logging;
using BoostForge.Core.Models;
using BoostForge.Core.State;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class StateStoreTests
{
    [Fact]
    public void State_round_trips_from_disk()
    {
        var folder = TempFolder();
        try
        {
            var path = Path.Combine(folder, "state.json");
            var store = new JsonStateStore(path, new NullLogger());
            var state = store.Load();
            state.IsBoosted = true;
            state.Changes.Add(new ChangeRecord
            {
                Category = ChangeCategory.Registry,
                Title = "Game DVR off",
                Target = @"reg:HKCU\System\GameConfigStore|GameDVR_Enabled",
                OldExisted = true,
                OldValue = "1",
                OldKind = "dword",
                NewValue = "0",
                Status = ChangeStatus.Applied,
                AppliedUtc = new DateTimeOffset(2026, 12, 13, 12, 30, 0, TimeSpan.Zero)
            });
            state.PausedApps.Add(new PausedApp { ProcessName = "Discord", ExecutablePath = @"C:\Discord.exe" });
            state.Profiles.Add(new GameProfile { Name = "Example", ExecutablePath = @"C:\g\g.exe" });
            store.Save(state);

            var reloaded = new JsonStateStore(path, new NullLogger()).Load();

            Assert.True(reloaded.IsBoosted);
            var change = Assert.Single(reloaded.Changes);
            Assert.Equal("1", change.OldValue);
            Assert.Equal("dword", change.OldKind);
            Assert.Equal(ChangeCategory.Registry, change.Category);
            Assert.Single(reloaded.PausedApps);
            Assert.Single(reloaded.Profiles);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Missing_file_gives_empty_state()
    {
        var folder = TempFolder();
        try
        {
            var state = new JsonStateStore(Path.Combine(folder, "state.json"), new NullLogger()).Load();

            Assert.False(state.IsBoosted);
            Assert.Empty(state.Changes);
            Assert.Equal(new[] { "1.1.1.1", "8.8.8.8" }, state.Settings.NetworkHosts);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Damaged_file_is_kept_aside_and_does_not_stop_the_app()
    {
        var folder = TempFolder();
        try
        {
            var path = Path.Combine(folder, "state.json");
            File.WriteAllText(path, "{ not json");

            var state = new JsonStateStore(path, new NullLogger()).Load();

            Assert.False(state.IsBoosted);
            Assert.NotEmpty(Directory.GetFiles(folder, "state.json.corrupt-*"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Save_creates_the_folder_when_it_is_missing()
    {
        var folder = TempFolder();
        try
        {
            var path = Path.Combine(folder, "nested", "state.json");
            new JsonStateStore(path, new NullLogger()).Save(new BoostState());

            Assert.True(File.Exists(path));
            Assert.Contains("\"SchemaVersion\": 1", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string TempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "boostforge-state-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }
}

using BoostForge.Core.Changes;
using BoostForge.Core.Hosting;
using BoostForge.Core.Models;
using BoostForge.Core.Services;
using BoostForge.Core.State;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class BoostEngineTests
{
    [Fact]
    public void Boost_saves_old_values_and_restore_after_reboot_puts_them_back()
    {
        var folder = CreateTempFolder();
        try
        {
            var statePath = Path.Combine(folder, "state.json");
            var store = new InMemorySettingStore();
            store.Seed(@"reg:HKCU\System\GameConfigStore|GameDVR_Enabled", "1", "dword");
            store.Seed(@"reg:HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize|EnableTransparency", "1", "dword");
            store.Seed("plan:active", PowerPlanIds.Balanced, "string");

            var clock = new FakeClock();
            var log = RecordingLogger.Null;
            var stateStore = new JsonStateStore(statePath, log);
            var engine = new BoostEngine(store, new FakeProcessController(), stateStore,
                new FakeRestorePointService(), new FakeAdmin(), clock, log);

            var report = engine.Boost(new BoostRequest { DnsMode = "Keep", UseUltimatePlan = false });

            Assert.True(report.Boosted);
            Assert.Contains(report.Steps, s => s.Title == "System restore point");
            Assert.Equal("0", store.Read(@"reg:HKCU\System\GameConfigStore|GameDVR_Enabled").Value);
            Assert.Equal(PowerPlanIds.HighPerformance, store.Read("plan:active").Value);
            Assert.True(File.Exists(statePath));

            // Simulate a reboot: new store objects, same files, values still boosted.
            var storeAfterReboot = new InMemorySettingStore();
            foreach (var pair in store.RawValues)
            {
                storeAfterReboot.Seed(pair.Key, pair.Value);
            }

            var engineAfterReboot = new BoostEngine(storeAfterReboot, new FakeProcessController(),
                new JsonStateStore(statePath, log), new FakeRestorePointService(), new FakeAdmin(), clock, log);
            var restore = engineAfterReboot.Restore(restartPausedApps: false);

            Assert.True(restore.FullyRestored);
            Assert.Equal("1", storeAfterReboot.Read(@"reg:HKCU\System\GameConfigStore|GameDVR_Enabled").Value);
            Assert.Equal("1", storeAfterReboot.Read(@"reg:HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize|EnableTransparency").Value);
            Assert.Equal(PowerPlanIds.Balanced, storeAfterReboot.Read("plan:active").Value);
            Assert.False(engineAfterReboot.CurrentState().IsBoosted);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Boost_is_refused_when_a_boost_is_already_active()
    {
        var folder = CreateTempFolder();
        try
        {
            var stateStore = new JsonStateStore(Path.Combine(folder, "state.json"), RecordingLogger.Null);
            var state = stateStore.Load();
            state.IsBoosted = true;
            stateStore.Save(state);
            var engine = new BoostEngine(new InMemorySettingStore(), new FakeProcessController(), stateStore,
                new FakeRestorePointService(), new FakeAdmin(), new FakeClock(), RecordingLogger.Null);

            var report = engine.Boost(new BoostRequest());

            Assert.False(report.Boosted);
            Assert.Equal(ChangeStatus.Skipped, report.Steps.Single().Status);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Steps_that_need_admin_are_skipped_not_failed_without_admin()
    {
        var folder = CreateTempFolder();
        try
        {
            var admin = new FakeAdmin { IsAdministrator = false };
            var engine = new BoostEngine(new InMemorySettingStore(), new FakeProcessController(),
                new JsonStateStore(Path.Combine(folder, "state.json"), RecordingLogger.Null),
                new FakeRestorePointService(), admin, new FakeClock(), RecordingLogger.Null);

            var report = engine.Boost(new BoostRequest
            {
                UseUltimatePlan = true,
                DisableGameDvr = false,
                DisableAnimations = false,
                DisableTransparency = false
            });

            Assert.Empty(report.Failed);
            Assert.Contains(report.Steps, s => s.Title == "Power plan: Ultimate Performance" && s.Status == ChangeStatus.Skipped);
            Assert.Contains(report.Steps, s => s.Title == "System restore point" && s.Status == ChangeStatus.Skipped);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Stopped_background_apps_are_recorded_and_restarted_on_restore()
    {
        var folder = CreateTempFolder();
        try
        {
            var processes = new FakeProcessController();
            processes.Apps.Add(new RunningAppInfo { ProcessName = "Discord", ProcessId = 42, ExecutablePath = @"C:\Apps\Discord.exe" });
            var engine = new BoostEngine(new InMemorySettingStore(), processes,
                new JsonStateStore(Path.Combine(folder, "state.json"), RecordingLogger.Null),
                new FakeRestorePointService(), new FakeAdmin(), new FakeClock(), RecordingLogger.Null);

            var report = engine.Boost(new BoostRequest
            {
                DisableAnimations = false,
                DisableTransparency = false,
                DisableGameDvr = false,
                UseUltimatePlan = false,
                BackgroundApps = { "Discord", "explorer" }
            });

            Assert.Equal(new[] { "Discord" }, processes.Stopped);
            Assert.Contains(report.Steps, s => s.Title == "Stopped Discord");

            engine.Restore();
            Assert.Contains(@"C:\Apps\Discord.exe", processes.Started);
            Assert.Empty(engine.CurrentState().PausedApps);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Restoration_point_failure_is_skipped_and_boost_continues()
    {
        var folder = CreateTempFolder();
        try
        {
            var engine = new BoostEngine(new InMemorySettingStore(), new FakeProcessController(),
                new JsonStateStore(Path.Combine(folder, "state.json"), RecordingLogger.Null),
                new FakeRestorePointService { Succeeds = false }, new FakeAdmin(), new FakeClock(), RecordingLogger.Null);

            var report = engine.Boost(new BoostRequest { UseUltimatePlan = false });

            Assert.True(report.Boosted);
            Assert.Contains(report.Steps, s => s.Title == "System restore point" && s.Status == ChangeStatus.Skipped);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string CreateTempFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "boostforge-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }
}

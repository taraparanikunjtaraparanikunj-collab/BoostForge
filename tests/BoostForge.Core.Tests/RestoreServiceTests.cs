using BoostForge.Core.Changes;
using BoostForge.Core.Models;
using BoostForge.Core.Services;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class RestoreServiceTests
{
    [Fact]
    public void Restore_puts_every_saved_value_back()
    {
        var store = new InMemorySettingStore();
        store.Seed("reg:HKCU\\A|One", "old1", "string");
        store.Seed("reg:HKCU\\A|Two", "2", "dword");
        var clock = new FakeClock();
        var applier = new ChangeApplier(clock, RecordingLogger.Null);
        var state = new BoostState();

        state.Changes.Add(applier.Apply(
            new PlannedChange("One", ChangeCategory.Registry, "reg:HKCU\\A|One", "new1", ValueKind: "string"),
            store, true).Record!);
        clock.Advance(TimeSpan.FromSeconds(1));
        state.Changes.Add(applier.Apply(
            new PlannedChange("Two", ChangeCategory.Registry, "reg:HKCU\\A|Two", "0", ValueKind: "dword"),
            store, true).Record!);

        var report = new RestoreService(clock, RecordingLogger.Null).Restore(state, store);

        Assert.True(report.FullyRestored);
        Assert.Equal("old1", store.Read("reg:HKCU\\A|One").Value);
        Assert.Equal("2", store.Read("reg:HKCU\\A|Two").Value);
        Assert.All(state.Changes, c => Assert.Equal(ChangeStatus.Restored, c.Status));
    }

    [Fact]
    public void Restore_is_idempotent_and_reports_nothing_to_do_second_time()
    {
        var store = new InMemorySettingStore();
        store.Seed("plan:active", "381b4222-f694-41f0-9685-ff5bb260df2e", "string");
        var clock = new FakeClock();
        var applier = new ChangeApplier(clock, RecordingLogger.Null);
        var state = new BoostState();
        state.Changes.Add(applier.Apply(
            new PlannedChange("Plan", ChangeCategory.PowerPlan, "plan:active", PowerPlanIds.HighPerformance),
            store, true).Record!);

        var service = new RestoreService(clock, RecordingLogger.Null);
        service.Restore(state, store);
        var second = service.Restore(state, store);

        Assert.Single(second.Steps);
        Assert.Equal(ChangeStatus.Skipped, second.Steps[0].Status);
        Assert.Equal("381b4222-f694-41f0-9685-ff5bb260df2e", store.Read("plan:active").Value);
    }

    [Fact]
    public void Failed_restore_keeps_the_record_active_and_reports_it()
    {
        var store = new InMemorySettingStore();
        store.Seed("reg:HKCU\\A|One", "old1");
        var clock = new FakeClock();
        var applier = new ChangeApplier(clock, RecordingLogger.Null);
        var state = new BoostState();
        var record = applier.Apply(
            new PlannedChange("One", ChangeCategory.Registry, "reg:HKCU\\A|One", "new1"),
            store, true).Record!;
        state.Changes.Add(record);
        store.FailWrites = true;

        var report = new RestoreService(clock, RecordingLogger.Null).Restore(state, store);

        Assert.False(report.FullyRestored);
        Assert.Equal(ChangeStatus.Failed, record.Status);
        Assert.Single(report.Failures);
    }

    [Fact]
    public void Non_reversible_priority_record_is_ignored_by_restore()
    {
        var state = new BoostState();
        state.Changes.Add(new ChangeRecord
        {
            Category = ChangeCategory.ProcessPriority,
            Title = "Game priority",
            Target = "proc:game",
            NewValue = "High",
            Status = ChangeStatus.Applied
        });

        var report = new RestoreService(new FakeClock(), RecordingLogger.Null)
            .Restore(state, new InMemorySettingStore());

        Assert.Single(report.Steps);
        Assert.Equal(ChangeStatus.Skipped, report.Steps[0].Status);
    }
}

using BoostForge.Core.Changes;
using BoostForge.Core.Models;
using BoostForge.Core.Services;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class ChangeApplierTests
{
    private const string Target = @"reg:HKCU\System\GameConfigStore|GameDVR_Enabled";

    [Fact]
    public void Apply_saves_the_old_value_before_writing()
    {
        var store = new InMemorySettingStore();
        store.Seed(Target, "1", "dword");
        var clock = new FakeClock();
        var applier = new ChangeApplier(clock, RecordingLogger.Null);

        var result = applier.Apply(
            new PlannedChange("Game DVR off", ChangeCategory.Registry, Target, "0", ValueKind: "dword"),
            store,
            isAdministrator: true);

        Assert.Equal(ChangeStatus.Applied, result.Status);
        Assert.NotNull(result.Record);
        Assert.True(result.Record!.OldExisted);
        Assert.Equal("1", result.Record.OldValue);
        Assert.Equal("dword", result.Record.OldKind);
        Assert.Equal("0", result.Record.NewValue);
        Assert.Equal(clock.UtcNow, result.Record.AppliedUtc);
        Assert.Equal("0", store.Read(Target).Value);
    }

    [Fact]
    public void Revert_writes_the_saved_old_value_back_exactly()
    {
        var store = new InMemorySettingStore();
        store.Seed(Target, "1", "dword");
        var applier = new ChangeApplier(new FakeClock(), RecordingLogger.Null);
        var applied = applier.Apply(
            new PlannedChange("Game DVR off", ChangeCategory.Registry, Target, "0", ValueKind: "dword"),
            store, true);

        var revert = applier.Revert(applied.Record!, store);

        Assert.Equal(ChangeStatus.Restored, revert.Status);
        Assert.Equal("1", store.Read(Target).Value);
        Assert.Equal("dword", store.Read(Target).Kind);
        Assert.Equal(ChangeStatus.Restored, applied.Record!.Status);
        Assert.NotNull(applied.Record.RestoredUtc);
    }

    [Fact]
    public void Revert_removes_a_value_that_did_not_exist_before()
    {
        var store = new InMemorySettingStore();
        var applier = new ChangeApplier(new FakeClock(), RecordingLogger.Null);
        var applied = applier.Apply(
            new PlannedChange("Transparency off", ChangeCategory.Registry, Target, "0", ValueKind: "dword"),
            store, true);

        Assert.False(applied.Record!.OldExisted);
        applier.Revert(applied.Record, store);

        Assert.False(store.Read(Target).Exists);
    }

    [Fact]
    public void Admin_only_change_is_skipped_without_admin_and_saves_nothing()
    {
        var store = new InMemorySettingStore();
        var applier = new ChangeApplier(new FakeClock(), RecordingLogger.Null);

        var result = applier.Apply(
            new PlannedChange("Policy", ChangeCategory.Registry, Target, "0", RequiresAdmin: true),
            store,
            isAdministrator: false);

        Assert.Equal(ChangeStatus.Skipped, result.Status);
        Assert.Null(result.Record);
        Assert.False(store.Read(Target).Exists);
    }

    [Fact]
    public void Write_failure_is_reported_as_failed_without_a_record()
    {
        var store = new InMemorySettingStore { FailWrites = true };
        var applier = new ChangeApplier(new FakeClock(), RecordingLogger.Null);

        var result = applier.Apply(
            new PlannedChange("Policy", ChangeCategory.Registry, Target, "0"),
            store, true);

        Assert.Equal(ChangeStatus.Failed, result.Status);
        Assert.Null(result.Record);
        Assert.Contains("Write failed", result.Message);
    }

    [Fact]
    public void Read_failure_is_reported_and_nothing_is_written()
    {
        var applier = new ChangeApplier(new FakeClock(), RecordingLogger.Null);
        var result = applier.Apply(
            new PlannedChange("Bad target", ChangeCategory.Registry, "not-a-target", "0"),
            new ThrowingStore(), true);

        Assert.Equal(ChangeStatus.Failed, result.Status);
        Assert.Contains("Could not read the old value", result.Message);
    }

    private sealed class ThrowingStore : ISettingStore
    {
        public SettingValue Read(string target) => throw new InvalidOperationException("Unknown target.");

        public void Write(string target, string value, string? kind) => throw new InvalidOperationException();

        public void Delete(string target) => throw new InvalidOperationException();
    }
}

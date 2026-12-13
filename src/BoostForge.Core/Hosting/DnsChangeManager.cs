using BoostForge.Core.Changes;
using BoostForge.Core.Models;
using BoostForge.Core.Network;
using BoostForge.Core.Services;
using BoostForge.Core.State;

namespace BoostForge.Core.Hosting;

/// <summary>DNS changes go through the same saved-value path as boost changes, so revert is exact.</summary>
public sealed class DnsChangeManager
{
    private readonly ISettingStore _store;
    private readonly IStateStore _stateStore;
    private readonly IAdminService _admin;
    private readonly IClock _clock;
    private readonly IAppLogger _log;

    public DnsChangeManager(
        ISettingStore store,
        IStateStore stateStore,
        IAdminService admin,
        IClock clock,
        IAppLogger log)
    {
        _store = store;
        _stateStore = stateStore;
        _admin = admin;
        _clock = clock;
        _log = log;
    }

    public string? CurrentServers(string adapterId)
    {
        try
        {
            var value = _store.Read(BoostPlanFactory.DnsTarget(adapterId));
            return value.Exists ? value.Value : null;
        }
        catch (Exception ex)
        {
            _log.Warn("Could not read the current DNS: " + ex.Message);
            return null;
        }
    }

    public ChangeResult Apply(string adapterId, string mode)
    {
        var servers = DnsPresets.GetServers(mode);
        if (servers is null)
        {
            return ChangeResult.Skipped("DNS", $"No known public resolver called \"{mode}\".");
        }

        var change = new PlannedChange(
            $"DNS: {mode}",
            ChangeCategory.Dns,
            BoostPlanFactory.DnsTarget(adapterId),
            DnsPresets.Format(servers),
            RequiresAdmin: true);

        var result = new ChangeApplier(_clock, _log).Apply(change, _store, _admin.IsAdministrator);
        if (result.Record is { } record)
        {
            var state = _stateStore.Load();
            state.Changes.Add(record);
            _stateStore.Save(state);
        }

        return result;
    }

    public ChangeResult Revert()
    {
        var state = _stateStore.Load();
        var last = state.Changes.LastOrDefault(c =>
            c.Category == ChangeCategory.Dns && c.Status == ChangeStatus.Applied);

        if (last is null)
        {
            return ChangeResult.Skipped("DNS", "BoostForge has not changed DNS on this PC.");
        }

        var result = new ChangeApplier(_clock, _log).Revert(last, _store);
        _stateStore.Save(state);
        return result;
    }

    public IEnumerable<ChangeRecord> DnsHistory()
    {
        var state = _stateStore.Load();
        return state.Changes.Where(c => c.Category == ChangeCategory.Dns).ToList();
    }
}

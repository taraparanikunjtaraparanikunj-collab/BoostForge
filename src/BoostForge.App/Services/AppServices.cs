using BoostForge.Core.Hosting;
using BoostForge.Core.Logging;
using BoostForge.Core.Services;
using BoostForge.Core.State;

namespace BoostForge.App.Services;

/// <summary>Creates every service once and shares it between pages.</summary>
public sealed class AppServices : IDisposable
{
    public static AppServices Current { get; } = new();

    private AppServices()
    {
        Log = CreateLogger();
        Clock = new SystemClock();
        Admin = new AdminService();
        State = new JsonStateStore(BoostForgePaths.StateFile, Log);

        Registry = new RegistrySettingStore();
        Power = new PowerPlanService();
        DnsSettings = new DnsService();
        Settings = new WindowsSettingStore(Registry, Power, DnsSettings);

        Processes = new ProcessController();
        RamCleanup = new RamCleanupService();
        RestorePoints = new RestorePointService();
        Events = new EventLogService();
        Monitor = new SystemMonitorService();
        Scanner = new GameScanner();
        Probe = new NetworkProbe();

        Engine = new BoostEngine(Settings, Processes, State, RestorePoints, Admin, Clock, Log, RamCleanup);
        Dns = new DnsChangeManager(Settings, State, Admin, Clock, Log);
        CrashGuard = new CrashGuardService(Events, Log, Clock);
    }

    public IAppLogger Log { get; }
    public IClock Clock { get; }
    public IAdminService Admin { get; }
    public IStateStore State { get; }
    public RegistrySettingStore Registry { get; }
    public PowerPlanService Power { get; }
    public DnsService DnsSettings { get; }
    public ISettingStore Settings { get; }
    public IProcessController Processes { get; }
    public IRamCleanupService RamCleanup { get; }
    public IRestorePointService RestorePoints { get; }
    public IEventLogService Events { get; }
    public SystemMonitorService Monitor { get; }
    public IGameLibraryScanner Scanner { get; }
    public INetworkProbe Probe { get; }
    public BoostEngine Engine { get; }
    public DnsChangeManager Dns { get; }
    public CrashGuardService CrashGuard { get; }

    public void Dispose()
    {
        try
        {
            CrashGuard.Stop();
            Monitor.Dispose();
        }
        catch (Exception)
        {
        }
    }

    private static IAppLogger CreateLogger()
    {
        try
        {
            Directory.CreateDirectory(BoostForgePaths.Root);
            return new FileLogger(BoostForgePaths.LogFile);
        }
        catch (Exception)
        {
            return new NullLogger();
        }
    }
}

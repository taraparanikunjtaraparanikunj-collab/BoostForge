using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BoostForge.App.Services;
using BoostForge.Core.Services;

namespace BoostForge.App.Pages;

public partial class SystemPage : UserControl, IRefreshable
{
    private readonly AppServices _services = AppServices.Current;
    private readonly DispatcherTimer _timer = new();

    public SystemPage()
    {
        InitializeComponent();
        _timer.Interval = TimeSpan.FromSeconds(2);
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    public void OnShown() => Refresh();

    private void Refresh()
    {
        try
        {
            var snapshot = _services.Monitor.Sample();

            CpuText.Text = snapshot.CpuPercent.ToString("0.0") + " %";
            GpuText.Text = snapshot.GpuPercent is { } gpu ? gpu.ToString("0.0") + " %" : "n/a";
            RamText.Text = (snapshot.FreeRamMb / 1024).ToString("0.0") + " GB free";

            DetailText.Text =
                $"Processes:      {snapshot.ProcessCount}\n" +
                $"RAM total:      {snapshot.TotalRamMb / 1024:0.0} GB\n" +
                $"RAM free:       {snapshot.FreeRamMb / 1024:0.0} GB\n" +
                $"CPU load:       {snapshot.CpuPercent:0.0} %\n" +
                $"GPU load:       {(snapshot.GpuPercent is { } value ? value.ToString("0.0") + " %" : "not available")}";

            GpuNoteText.Text = snapshot.GpuNote ?? string.Empty;
            TemperatureText.Text = snapshot.TemperatureNote ?? string.Empty;

            TopCpuList.ItemsSource = snapshot.TopCpu
                .Select(process => $"{process.Name,-28} {process.CpuPercent,6:0.0} %")
                .ToList();

            TopRamList.ItemsSource = snapshot.TopMemory
                .Select(process => $"{process.Name,-28} {process.MemoryMb,7:0.0} MB")
                .ToList();
        }
        catch (Exception ex)
        {
            DetailText.Text = "Could not read system values: " + ex.Message;
        }
    }
}

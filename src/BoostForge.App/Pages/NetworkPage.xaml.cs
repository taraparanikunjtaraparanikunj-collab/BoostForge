using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using BoostForge.App.Services;
using BoostForge.App.Ui;
using BoostForge.Core.Network;
using BoostForge.Core.Services;

namespace BoostForge.App.Pages;

public partial class NetworkPage : UserControl, IRefreshable
{
    private readonly AppServices _services = AppServices.Current;
    private readonly Dictionary<string, List<PingSample>> _samples = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<double> _jitterHistory = new();
    private readonly JitterAlertEvaluator _alert = new(samplesToWarn: 3);
    private readonly DispatcherTimer _timer = new();
    private List<string> _hosts = new();
    private int _limitMs = 30;
    private int _busy;

    public NetworkPage()
    {
        InitializeComponent();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += OnTick;

        JitterChart.SetBrushes(
            (System.Windows.Media.Brush)Application.Current.Resources["Accent"],
            (System.Windows.Media.Brush)Application.Current.Resources["TextSecondary"],
            (System.Windows.Media.Brush)Application.Current.Resources["PanelBorder"]);

        Loaded += (_, _) => LoadSettings();
        Unloaded += (_, _) => _timer.Stop();
    }

    public void OnShown()
    {
        RefreshDnsText();
        if (_timer.IsEnabled == false && IsLoaded)
        {
            _timer.Start();
        }
    }

    private void LoadSettings()
    {
        var settings = _services.State.Load().Settings;
        _hosts = new List<string>(settings.NetworkHosts);
        _limitMs = settings.JitterLimitMs;
        JitterLimitBox.Text = _limitMs.ToString();

        DnsCombo.ItemsSource = DnsPresets.Modes.Where(mode =>
            !mode.Equals(DnsPresets.KeepMode, StringComparison.OrdinalIgnoreCase)).ToList();
        DnsCombo.SelectedIndex = 0;
        RefreshHostList();
        RefreshDnsText();
        _timer.Start();
    }

    private void RefreshHostList()
    {
        HostList.ItemsSource = null;
        HostList.ItemsSource = _hosts;
    }

    private void AddHostButton_Click(object sender, RoutedEventArgs e)
    {
        var host = AddHostBox.Text.Trim();
        if (host.Length < 3 || host.Contains(' '))
        {
            return;
        }

        if (!_hosts.Contains(host, StringComparer.OrdinalIgnoreCase))
        {
            _hosts.Add(host);
            var state = _services.State.Load();
            state.Settings.NetworkHosts = new List<string>(_hosts);
            _services.State.Save(state);
        }

        AddHostBox.Text = string.Empty;
        RefreshHostList();
    }

    private void RemoveHostButton_Click(object sender, RoutedEventArgs e)
    {
        if (HostList.SelectedItem is not string host || _hosts.Count <= 1)
        {
            return;
        }

        _hosts.Remove(host);
        _samples.Remove(host);
        var state = _services.State.Load();
        state.Settings.NetworkHosts = new List<string>(_hosts);
        _services.State.Save(state);
        RefreshHostList();
    }

    private void SaveLimitButton_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(JitterLimitBox.Text.Trim(), out var value) || value < 1 || value > 5000)
        {
            WarningText.Text = "Put a whole number between 1 and 5000.";
            return;
        }

        _limitMs = value;
        _alert.Reset();
        var state = _services.State.Load();
        state.Settings.JitterLimitMs = value;
        _services.State.Save(state);
        WarningText.Text = "Limit saved: " + value + " ms.";
    }

    private async void OnTick(object? sender, EventArgs e)
    {
        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            var now = DateTimeOffset.UtcNow;
            var cutoff = now.AddMinutes(-10);

            foreach (var host in _hosts.ToList())
            {
                var result = await _services.Probe.ProbeAsync(host, 1500, CancellationToken.None);
                if (!_samples.TryGetValue(host, out var list))
                {
                    list = new List<PingSample>();
                    _samples[host] = list;
                }

                list.Add(new PingSample(now, host, result.Success, result.RttMs));
                list.RemoveAll(sample => sample.TimeUtc < cutoff);
            }

            var worstJitter = 0.0;
            var lines = new List<string>();
            foreach (var host in _hosts)
            {
                if (!_samples.TryGetValue(host, out var list) || list.Count == 0)
                {
                    continue;
                }

                var stats = JitterCalculator.ComputeForHost(list, host);
                worstJitter = Math.Max(worstJitter, stats.JitterMs);
                var loss = stats.PacketLossPercent.ToString("0.0");
                lines.Add($"{host,-18} {stats.AverageRttMs,7:0.0} ms avg | jitter {stats.JitterMs,5:0.0} ms | loss {loss,5}% | {stats.Sent} sent");
            }

            MetricsText.Text = string.Join(Environment.NewLine, lines);
            _jitterHistory.Add(worstJitter);
            if (_jitterHistory.Count > 600)
            {
                _jitterHistory.RemoveRange(0, _jitterHistory.Count - 600);
            }

            var chartMax = Math.Max(_limitMs * 2.0, _jitterHistory.Count == 0 ? _limitMs * 2.0 : _jitterHistory.Max() * 1.2);
            JitterChart.SetSeries(_jitterHistory, chartMax);

            if (_alert.Update(worstJitter, _limitMs))
            {
                WarningText.Text = $"Jitter warning: {worstJitter:0.0} ms is above your limit of {_limitMs} ms for 3 samples in a row.";
            }
            else if (_alert.OverLimitStreak == 0)
            {
                WarningText.Text = string.Empty;
            }
        }
        catch (Exception ex)
        {
            _services.Log.Warn("Network sample failed: " + ex.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private void RefreshDnsText()
    {
        try
        {
            DnsCurrentText.Text = "Current: " + _services.DnsSettings.DescribeCurrent(DnsService.PrimaryAdapter);
        }
        catch (Exception ex)
        {
            DnsCurrentText.Text = "Could not read DNS: " + ex.Message;
        }
    }

    private void ApplyDnsButton_Click(object sender, RoutedEventArgs e)
    {
        var mode = DnsCombo.SelectedItem as string;
        if (mode is null)
        {
            return;
        }

        var result = _services.Dns.Apply(DnsService.PrimaryAdapter, mode);
        DnsResultText.Text = $"[{result.Status}] {result.Message}";
        RefreshDnsText();
    }

    private void RevertDnsButton_Click(object sender, RoutedEventArgs e)
    {
        var result = _services.Dns.Revert();
        DnsResultText.Text = $"[{result.Status}] {result.Message}";
        RefreshDnsText();
    }
}

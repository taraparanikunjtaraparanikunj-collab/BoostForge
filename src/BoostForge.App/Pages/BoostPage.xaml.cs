using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using BoostForge.App.Services;
using BoostForge.Core.Changes;
using BoostForge.Core.Models;
using BoostForge.Core.Network;

namespace BoostForge.App.Pages;

public partial class BoostPage : UserControl, IRefreshable
{
    private readonly AppServices _services = AppServices.Current;

    public BoostPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            LoadSettings();
            RefreshMeasured();
            RefreshStatus();
        };
    }

    public void OnShown()
    {
        RefreshMeasured();
        RefreshStatus();
    }

    private void LoadSettings()
    {
        var settings = _services.State.Load().Settings;
        UltimatePlanCheck.IsChecked = settings.UseUltimatePlan;
        RestorePointCheck.IsChecked = settings.CreateRestorePoint;
        GameDvrCheck.IsChecked = settings.DisableGameDvr;
        AnimationsCheck.IsChecked = settings.DisableAnimations;
        TransparencyCheck.IsChecked = settings.DisableTransparency;
        CleanRamCheck.IsChecked = settings.CleanRam;

        DnsCombo.ItemsSource = DnsPresets.Modes;
        DnsCombo.SelectedItem = DnsPresets.Modes.FirstOrDefault(m =>
            m.Equals(settings.DnsMode, StringComparison.OrdinalIgnoreCase)) ?? DnsPresets.KeepMode;

        PriorityCombo.ItemsSource = Enum.GetNames<GamePriority>();
        PriorityCombo.SelectedItem = settings.DefaultPriority.ToString();

        GamePathBox.Text = settings.LastGameExecutable ?? string.Empty;
        RefreshAppList(settings.BackgroundApps);
    }

    private void RefreshAppList(IReadOnlyCollection<string> preselected)
    {
        try
        {
            var names = _services.Processes.ListRunningApps()
                .Select(app => app.ProcessName)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(name => name)
                .ToList();

            AppList.ItemsSource = names;
            foreach (var name in names.Where(n => preselected.Contains(n, StringComparer.OrdinalIgnoreCase)))
            {
                AppList.SelectedItems.Add(name);
            }

            var state = _services.State.Load();
            AppsHint.Text = $"{names.Count} user apps are running now. " +
                            $"{state.PausedApps.Count} app(s) were closed by the last boost.";
        }
        catch (Exception ex)
        {
            AppsHint.Text = "Could not list running apps: " + ex.Message;
        }
    }

    private void RefreshStatus()
    {
        var state = _services.State.Load();
        StatusText.Text = state.IsBoosted
            ? $"Boost is active. {state.ActiveChanges.Count()} saved value(s) can be put back with Restore."
            : "No boost is active. Nothing on this PC is changed.";
        RestoreButton.IsEnabled = state.Changes.Any(c => c.Status == ChangeStatus.Applied && c.IsReversible);
        AdminLine();
    }

    private void AdminLine()
    {
        if (!_services.Admin.IsAdministrator)
        {
            StatusText.Text += "\nWindows started BoostForge without administrator rights. Steps that need admin are skipped.";
        }
    }

    private void RefreshMeasured()
    {
        try
        {
            var snapshot = _services.Monitor.Sample();
            var plan = _services.Power.GetActivePlanId();
            var dns = _services.DnsSettings.DescribeCurrent(DnsService.PrimaryAdapter);

            MeasuredText.Text =
                $"RAM free:            {snapshot.FreeRamMb / 1024:0.0} GB of {snapshot.TotalRamMb / 1024:0.0} GB\n" +
                $"Background processes: {snapshot.ProcessCount}\n" +
                $"Power plan:          {_services.Power.DescribePlan(plan)}\n" +
                $"DNS:                 {dns}\n" +
                $"Administrator:       {(_services.Admin.IsAdministrator ? "yes" : "no")}\n\n" +
                "No FPS number is shown. BoostForge does not measure FPS.\n" +
                "These values are measured on this PC now.";
        }
        catch (Exception ex)
        {
            MeasuredText.Text = "Could not read the measured values: " + ex.Message;
        }
    }

    private void RefreshMeasuredButton_Click(object sender, RoutedEventArgs e) => RefreshMeasured();

    private void RefreshAppsButton_Click(object sender, RoutedEventArgs e)
    {
        var selected = AppList.SelectedItems.Cast<object>().Select(o => o.ToString()!).ToList();
        RefreshAppList(selected);
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick the game executable",
            Filter = "Executables (*.exe)|*.exe"
        };
        if (dialog.ShowDialog() == true)
        {
            GamePathBox.Text = dialog.FileName;
        }
    }

    private async void BoostButton_Click(object sender, RoutedEventArgs e)
    {
        BoostButton.IsEnabled = false;
        RunSummary.Text = "Working...";
        StepsList.ItemsSource = null;

        try
        {
            var settings = CollectSettings();
            var state = _services.State.Load();
            state.Settings = settings;
            _services.State.Save(state);

            var request = new BoostRequest
            {
                UseUltimatePlan = settings.UseUltimatePlan,
                CreateRestorePoint = settings.CreateRestorePoint,
                DisableGameDvr = settings.DisableGameDvr,
                DisableAnimations = settings.DisableAnimations,
                DisableTransparency = settings.DisableTransparency,
                CleanRam = settings.CleanRam,
                DnsMode = settings.DnsMode,
                DnsAdapterId = _services.DnsSettings.GetPrimaryAdapter()?.Id ?? DnsService.PrimaryAdapter,
                GameExecutablePath = settings.LastGameExecutable,
                Priority = settings.DefaultPriority,
                BackgroundApps = new List<string>(settings.BackgroundApps)
            };

            var report = await Task.Run(() => _services.Engine.Boost(request));
            ShowSteps(report.Steps, report.Boosted
                ? "Boost done: " + report.Summary
                : "Boost did not apply. " + report.Summary);
            RefreshMeasured();
            RefreshStatus();
        }
        catch (Exception ex)
        {
            _services.Log.Error("Boost failed: " + ex);
            ShowSteps(new[]
            {
                ChangeResult.Failed("Boost", ex.Message)
            }, "Boost stopped with an error.");
        }
        finally
        {
            BoostButton.IsEnabled = true;
        }
    }

    private async void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        RestoreButton.IsEnabled = false;
        RunSummary.Text = "Restoring...";

        try
        {
            var report = await Task.Run(() => _services.Engine.Restore(restartPausedApps: true));
            ShowSteps(report.Steps, "Restore: " + report.Summary);
            RefreshMeasured();
            RefreshStatus();
        }
        catch (Exception ex)
        {
            _services.Log.Error("Restore failed: " + ex);
            ShowSteps(new[] { ChangeResult.Failed("Restore", ex.Message) }, "Restore stopped with an error.");
        }
        finally
        {
            RestoreButton.IsEnabled = true;
        }
    }

    private AppSettings CollectSettings()
    {
        var settings = _services.State.Load().Settings;
        settings.UseUltimatePlan = UltimatePlanCheck.IsChecked == true;
        settings.CreateRestorePoint = RestorePointCheck.IsChecked == true;
        settings.DisableGameDvr = GameDvrCheck.IsChecked == true;
        settings.DisableAnimations = AnimationsCheck.IsChecked == true;
        settings.DisableTransparency = TransparencyCheck.IsChecked == true;
        settings.CleanRam = CleanRamCheck.IsChecked == true;
        settings.DnsMode = DnsCombo.SelectedItem as string ?? DnsPresets.KeepMode;
        settings.BackgroundApps = AppList.SelectedItems.Cast<object>().Select(o => o.ToString()!).ToList();

        var path = GamePathBox.Text.Trim();
        settings.LastGameExecutable = path.Length == 0 ? null : path;

        if (Enum.TryParse<GamePriority>(PriorityCombo.SelectedItem as string, out var priority))
        {
            settings.DefaultPriority = priority;
        }

        return settings;
    }

    private void ShowSteps(IReadOnlyList<ChangeResult> steps, string summary)
    {
        RunSummary.Text = summary;
        StepsList.ItemsSource = steps
            .Select(step => $"[{step.Status}] {step.Title} | {step.Message}")
            .ToList();

        if (steps.Count > 0)
        {
            StepsList.ScrollIntoView(StepsList.Items[0]);
        }
    }
}

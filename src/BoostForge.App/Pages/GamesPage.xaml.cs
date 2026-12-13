using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using BoostForge.App.Services;
using BoostForge.Core.Crashes;
using BoostForge.Core.Models;
using BoostForge.Core.Services;

namespace BoostForge.App.Pages;

public partial class GamesPage : UserControl, IRefreshable
{
    private readonly AppServices _services = AppServices.Current;
    private List<GameProfile> _profiles = new();
    private GameProfile? _selected;

    public GamesPage()
    {
        InitializeComponent();
        BudgetPriorityCombo.ItemsSource = Enum.GetNames<GamePriority>();
        Loaded += (_, _) => LoadProfiles();

        _services.CrashGuard.StatusChanged += OnGuardStatusChanged;
        _services.CrashGuard.CrashReportSaved += OnCrashReportSaved;
        Unloaded += (_, _) =>
        {
            _services.CrashGuard.StatusChanged -= OnGuardStatusChanged;
            _services.CrashGuard.CrashReportSaved -= OnCrashReportSaved;
        };
    }

    public void OnShown()
    {
        UpdateGuardStatus();
    }

    private void LoadProfiles()
    {
        _profiles = _services.State.Load().Profiles;
        RefreshList();
        LibraryStatus.Text = _profiles.Count == 0
            ? "No games yet. Scan the libraries or add an EXE."
            : $"{_profiles.Count} profile(s) saved.";
    }

    private void RefreshList()
    {
        var keepId = _selected?.Id;
        ProfileList.ItemsSource = null;
        ProfileList.ItemsSource = _profiles;
        if (keepId is not null)
        {
            ProfileList.SelectedItem = _profiles.FirstOrDefault(p => p.Id == keepId);
        }
        else if (_profiles.Count > 0)
        {
            ProfileList.SelectedIndex = 0;
        }
    }

    private void ProfileList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selected = ProfileList.SelectedItem as GameProfile;
        if (_selected is null)
        {
            SelectedPath.Text = "No game selected.";
            return;
        }

        SelectedPath.Text = _selected.ExecutablePath;
        BoostOnLaunchCheck.IsChecked = _selected.BoostOnLaunch;
        AutoRestartCheck.IsChecked = _selected.AutoRestartOnCrash;
        BudgetPriorityCombo.SelectedItem = _selected.Priority.ToString();
        AppsBox.Text = string.Join(", ", _selected.BackgroundApps);
        LaunchButton.IsEnabled = File.Exists(_selected.ExecutablePath);
        StopButton.IsEnabled = _services.CrashGuard.IsWatching;
    }

    private async void ScanButton_Click(object sender, RoutedEventArgs e)
    {
        ScanButton.IsEnabled = false;
        LibraryStatus.Text = "Reading Steam and Epic library files...";
        try
        {
            var found = await Task.Run(() => _services.Scanner.Scan());
            var added = 0;
            foreach (var game in found)
            {
                if (_profiles.Any(p => p.ExecutablePath.Equals(game.ExecutablePath, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                _profiles.Add(GameProfile.FromDiscovered(game));
                added++;
            }

            SaveProfiles();
            LibraryStatus.Text = found.Count == 0
                ? "No Steam or Epic library found. Add the game EXE by hand."
                : $"Found {found.Count} game(s), added {added} new profile(s).";
        }
        catch (Exception ex)
        {
            LibraryStatus.Text = "Scan failed: " + ex.Message;
        }
        finally
        {
            ScanButton.IsEnabled = true;
        }
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Pick the game executable",
            Filter = "Executables (*.exe)|*.exe"
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        var name = PathTools.FileNameWithoutExtension(dialog.FileName);
        var profile = new GameProfile
        {
            Name = name,
            ExecutablePath = dialog.FileName,
            Launcher = "Manual",
            Priority = GamePriority.High
        };

        _profiles.Add(profile);
        SaveProfiles();
        RefreshList();
        ProfileList.SelectedItem = profile;
        LibraryStatus.Text = "Added " + name + ".";
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        if (_services.CrashGuard.IsWatching &&
            string.Equals(_services.CrashGuard.WatchingName, _selected.Name, StringComparison.OrdinalIgnoreCase))
        {
            _services.CrashGuard.Stop();
        }

        _profiles.Remove(_selected);
        _selected = null;
        SaveProfiles();
        RefreshList();
        LibraryStatus.Text = "Profile removed.";
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        _selected.BoostOnLaunch = BoostOnLaunchCheck.IsChecked == true;
        _selected.AutoRestartOnCrash = AutoRestartCheck.IsChecked == true;
        if (Enum.TryParse<GamePriority>(BudgetPriorityCombo.SelectedItem as string, out var priority))
        {
            _selected.Priority = priority;
        }

        _selected.BackgroundApps = AppsBox.Text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        SaveProfiles();
        RefreshList();
        LibraryStatus.Text = "Profile saved: " + _selected.Name;
    }

    private void LaunchButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null)
        {
            return;
        }

        SaveButton_Click(sender, e);

        if (!File.Exists(_selected.ExecutablePath))
        {
            LastCrashText.Text = "The game file is missing: " + _selected.ExecutablePath;
            return;
        }

        if (_selected.BoostOnLaunch)
        {
            var request = new Core.Changes.BoostRequest
            {
                UseUltimatePlan = true,
                CreateRestorePoint = false,
                DisableGameDvr = true,
                DisableAnimations = true,
                DisableTransparency = true,
                DnsMode = "Keep",
                GameExecutablePath = _selected.ExecutablePath,
                Priority = _selected.Priority,
                BackgroundApps = new List<string>(_selected.BackgroundApps)
            };

            var report = _services.Engine.Boost(request);
            LastCrashText.Text = "Boost on launch: " + report.Summary;
        }

        _services.CrashGuard.Start(_selected);
        UpdateGuardStatus();
    }

    private void StopButton_Click(object sender, RoutedEventArgs e)
    {
        _services.CrashGuard.Stop();
        UpdateGuardStatus();
    }

    private void OnGuardStatusChanged(string status)
    {
        Dispatcher.Invoke(() =>
        {
            GuardStatus.Text = status;
            StopButton.IsEnabled = _services.CrashGuard.IsWatching;
            if (!_services.CrashGuard.IsWatching)
            {
                LaunchButton.IsEnabled = _selected is not null && File.Exists(_selected.ExecutablePath);
            }
        });
    }

    private void OnCrashReportSaved(CrashInfo info, string path)
    {
        Dispatcher.Invoke(() =>
        {
            LastCrashText.Text = $"Crash saved: {CrashDetector.DescribeExitCode(info.ExitCode)}\n{path}";
        });
    }

    private void UpdateGuardStatus()
    {
        GuardStatus.Text = _services.CrashGuard.IsWatching
            ? "Watching " + _services.CrashGuard.WatchingName
            : "Crash guard is idle.";
        StopButton.IsEnabled = _services.CrashGuard.IsWatching;
    }

    private void SaveProfiles()
    {
        var state = _services.State.Load();
        state.Profiles = _profiles;
        _services.State.Save(state);
    }
}

using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using BoostForge.App.Services;
using BoostForge.Core.State;

namespace BoostForge.App.Pages;

public partial class SettingsPage : UserControl, IRefreshable
{
    private readonly AppServices _services = AppServices.Current;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public void OnShown() => Refresh();

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();

    private void Refresh()
    {
        DataPathText.Text = BoostForgePaths.Root;
        var state = _services.State.Load();
        SavedText.Text =
            $"{state.Changes.Count} saved change(s), {state.ActiveChanges.Count()} still active, " +
            $"{state.Profiles.Count} game profile(s), {(state.IsBoosted ? "boost active" : "no boost active")}.";
    }

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e) => OpenFolder(BoostForgePaths.Root);

    private void OpenCrashButton_Click(object sender, RoutedEventArgs e) => OpenFolder(BoostForgePaths.CrashFolder);

    private void RestoreButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var report = _services.Engine.Restore(restartPausedApps: true);
            RestoreText.Text = report.Summary;
            Refresh();
        }
        catch (Exception ex)
        {
            RestoreText.Text = "Restore failed: " + ex.Message;
        }
    }

    private static void OpenFolder(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "BoostForge");
        }
    }
}

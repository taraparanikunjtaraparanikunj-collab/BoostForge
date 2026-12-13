using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using BoostForge.App.Services;
using BoostForge.Core.Logging;
using BoostForge.Core.Models;
using BoostForge.Core.State;

namespace BoostForge.App.Pages;

public partial class LogsPage : UserControl, IRefreshable
{
    private readonly AppServices _services = AppServices.Current;

    public LogsPage()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    public void OnShown() => Refresh();

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => Refresh();

    private void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(BoostForgePaths.Root);
            Process.Start(new ProcessStartInfo(BoostForgePaths.Root) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "BoostForge");
        }
    }

    private void Refresh()
    {
        var state = _services.State.Load();

        ChangesSummary.Text =
            $"{state.Changes.Count} saved record(s), {state.ActiveChanges.Count()} still active. State file: {BoostForgePaths.StateFile}";

        ChangesList.ItemsSource = state.Changes
            .OrderByDescending(change => change.AppliedUtc)
            .Select(FormatChange)
            .ToList();

        LogBox.Text = FileLogger.Tail(BoostForgePaths.LogFile, 300);
        LogBox.ScrollToEnd();
    }

    private static string FormatChange(ChangeRecord change)
    {
        var oldValue = change.OldExisted ? change.OldValue : "(not set)";
        return $"{change.AppliedUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} [{change.Status}] {change.Title} | " +
               $"{change.Target}: {oldValue} -> {change.NewValue}";
    }
}

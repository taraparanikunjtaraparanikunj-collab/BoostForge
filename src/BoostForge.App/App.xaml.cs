using System.Windows;
using System.Windows.Threading;
using BoostForge.App.Services;

namespace BoostForge.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppServices.Current.Log.Error("Unhandled error: " + args.ExceptionObject);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppServices.Current.Log.Error("Unhandled UI error: " + e.Exception);
        MessageBox.Show(
            "BoostForge hit an error:\n\n" + e.Exception.Message +
            "\n\nThe log file is in " + Core.State.BoostForgePaths.Root,
            "BoostForge",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        AppServices.Current.Dispose();
        base.OnExit(e);
    }
}

using System.Windows;
using System.Windows.Controls;
using BoostForge.App.Pages;
using BoostForge.App.Services;

namespace BoostForge.App;

public interface IRefreshable
{
    void OnShown();
}

public partial class MainWindow : Window
{
    private readonly Dictionary<int, UserControl> _pages = new();

    public MainWindow()
    {
        InitializeComponent();

        var services = AppServices.Current;
        AdminText.Text = services.Admin.IsAdministrator
            ? "Running as administrator."
            : "Running without administrator rights. Steps that need admin are skipped.";

        Nav.SelectedIndex = 0;
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Host is null || Nav.SelectedIndex < 0)
        {
            return;
        }

        var index = Nav.SelectedIndex;
        if (!_pages.TryGetValue(index, out var page))
        {
            page = index switch
            {
                0 => new BoostPage(),
                1 => new GamesPage(),
                2 => new NetworkPage(),
                3 => new SystemPage(),
                4 => new LogsPage(),
                _ => new SettingsPage()
            };
            _pages[index] = page;
        }

        Host.Content = page;
        (page as IRefreshable)?.OnShown();
    }
}

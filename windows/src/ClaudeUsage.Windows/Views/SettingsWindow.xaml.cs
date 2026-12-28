using System.Windows;
using System.Windows.Input;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// The settings window: the macOS page and one more card for what only Windows has. Every control
/// writes into the shared settings, so the tray and the widgets follow at once.
/// </summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow(SurfaceContext context, SettingsWindowServices services)
    {
        ViewModel = new SettingsViewModel(context, services);
        InitializeComponent();
        DesignScope.FollowAppTheme(this);
        WindowCaption.FollowAppTheme(this);
        DataContext = ViewModel;
        AccountList.ShowGemini(new GeminiStatusContext(context.Store, context.GeminiConnection, context.Actions));

        // The permission can change in the Windows settings while this window is in the background.
        Loaded += OnShown;
        Activated += OnShown;
        Closed += (_, _) => ViewModel.Dispose();
    }

    public SettingsViewModel ViewModel { get; }

    private async void OnShown(object? sender, EventArgs e) =>
        await ViewModel.Notifications.Notifications.RefreshAuthorizationAsync();

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }
}

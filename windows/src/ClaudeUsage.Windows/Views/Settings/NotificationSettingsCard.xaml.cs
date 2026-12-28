using System.Windows;
using ClaudeUsage.Windows.ViewModels.Settings;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views.Settings;

/// <summary>
/// The "Notifications" card, which also holds the update check. Its data context is a
/// <see cref="NotificationSettingsModel"/>. The services report their own failures as text.
/// </summary>
public partial class NotificationSettingsCard : UserControl
{
    public NotificationSettingsCard() => InitializeComponent();

    private NotificationSettingsModel? Model => DataContext as NotificationSettingsModel;

    private async void OnRequestPermission(object sender, RoutedEventArgs e)
    {
        if (Model is { } model)
        {
            await model.Notifications.RequestAuthorizationAsync();
        }
    }

    private async void OnSendTest(object sender, RoutedEventArgs e)
    {
        if (Model is { } model)
        {
            await model.Notifications.SendTestAsync();
        }
    }

    private void OnOpenNotificationSettings(object sender, RoutedEventArgs e) =>
        Model?.Notifications.OpenSystemSettings();

    private void OnCheckForUpdates(object sender, RoutedEventArgs e) => Model?.Actions.CheckForUpdates();

    private async void OnPresentUpdate(object sender, RoutedEventArgs e)
    {
        if (Model is { } model)
        {
            await model.Updates.PresentAsync();
        }
    }
}

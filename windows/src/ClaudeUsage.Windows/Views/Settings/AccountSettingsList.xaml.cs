using System.Windows;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.ViewModels.Settings;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views.Settings;

/// <summary>The "Account" section. Its data context is an <see cref="AccountSettingsModel"/>.</summary>
public partial class AccountSettingsList : UserControl
{
    public AccountSettingsList() => InitializeComponent();

    private AccountSettingsModel? Model => DataContext as AccountSettingsModel;

    /// <summary>The Gemini row needs the connection and not only the settings.</summary>
    internal void ShowGemini(GeminiStatusContext context) => GeminiHost.Child = new GeminiAccountRow(context);

    private void OnSignOutOfClaude(object sender, RoutedEventArgs e) => Model?.Actions.DisconnectClaude();

    private void OnOpenCodexUsage(object sender, RoutedEventArgs e) => Model?.Actions.OpenCodexUsagePage();
}

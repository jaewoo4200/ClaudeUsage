using System.Windows;
using ClaudeUsage.Windows.ViewModels.Settings;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views.Settings;

/// <summary>The "Companion" card. Its data context is a <see cref="CompanionSettingsModel"/>.</summary>
public partial class CompanionSettingsCard : UserControl
{
    public CompanionSettingsCard() => InitializeComponent();

    private CompanionSettingsModel? Model => DataContext as CompanionSettingsModel;

    private void OnOpenHistory(object sender, RoutedEventArgs e) => Model?.Actions.OpenHistory();

    private void OnClearHistory(object sender, RoutedEventArgs e) => Model?.Actions.ClearHistory();
}

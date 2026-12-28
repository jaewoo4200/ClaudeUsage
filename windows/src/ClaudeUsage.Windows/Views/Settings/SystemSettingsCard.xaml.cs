using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views.Settings;

/// <summary>
/// The "System" card, which only Windows has. Its data context is the <c>SettingsViewModel</c>.
/// </summary>
public partial class SystemSettingsCard : UserControl
{
    public SystemSettingsCard() => InitializeComponent();
}

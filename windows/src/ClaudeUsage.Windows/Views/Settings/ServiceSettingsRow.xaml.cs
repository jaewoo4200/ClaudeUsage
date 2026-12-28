using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views.Settings;

/// <summary>The "Services" section. Its data context is a <c>ServiceSettingsModel</c>.</summary>
public partial class ServiceSettingsRow : UserControl
{
    public ServiceSettingsRow() => InitializeComponent();
}

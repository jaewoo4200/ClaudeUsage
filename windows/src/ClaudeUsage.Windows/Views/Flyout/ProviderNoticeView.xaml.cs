using System.Windows;
using System.Windows.Automation;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>
/// Shows a <see cref="ProviderNotice"/> and takes no space without one. Its elements stay, so the
/// button keeps the keyboard focus when only the text changes.
/// </summary>
internal partial class ProviderNoticeView : UserControl
{
    private readonly IAppActions _actions;
    private ProviderNotice? _shown;

    public ProviderNoticeView(IAppActions actions)
    {
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        InitializeComponent();
        Show(ProviderNotice.None);
    }

    public void Show(ProviderNotice notice)
    {
        ArgumentNullException.ThrowIfNull(notice);
        if (notice == _shown)
        {
            return;
        }

        _shown = notice;
        LoadingText.Text = notice.Text;
        WholeWordText.SetText(MessageText, notice.Text);
        WholeWordText.SetText(ActionText, notice.Text);
        WholeWordText.SetText(ErrorText, notice.Text);
        ActionButtonText.Text = notice.ButtonText;
        ErrorButtonText.Text = notice.ButtonText;
        AutomationProperties.SetName(ActionButton, notice.ButtonText);
        AutomationProperties.SetName(ErrorButton, notice.ButtonText);

        SetVisible(this, notice.Kind != ProviderNoticeKind.None);
        SetVisible(LoadingView, notice.Kind == ProviderNoticeKind.Loading);
        SetVisible(MessageText, notice.Kind == ProviderNoticeKind.Message);
        SetVisible(ActionView, notice.Kind == ProviderNoticeKind.Action);
        SetVisible(ErrorView, notice.Kind == ProviderNoticeKind.Error);
    }

    private void OnButtonClick(object sender, RoutedEventArgs e)
    {
        switch (_shown?.Command)
        {
            case ProviderNoticeCommand.SignInToClaude:
                _actions.OpenClaudeLogin();
                break;
            case ProviderNoticeCommand.Retry:
                _actions.Refresh();
                break;
            case ProviderNoticeCommand.OpenCodexUsagePage:
                _actions.OpenCodexUsagePage();
                break;
        }
    }

    private static void SetVisible(UIElement element, bool isVisible) =>
        element.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
}

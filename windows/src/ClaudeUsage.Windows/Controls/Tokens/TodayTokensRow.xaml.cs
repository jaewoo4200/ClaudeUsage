using System.Windows;
using System.Windows.Automation;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// The "tokens today" line of the horizontal widget, 17 high and as wide as its host. The whole
/// line is a button for the token details. Set <see cref="Store"/> and <see cref="Actions"/>.
/// </summary>
public partial class TodayTokensRow : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty StoreProperty = DependencyProperty.Register(
        nameof(Store),
        typeof(UsageStore),
        typeof(TodayTokensRow),
        new PropertyMetadata(null, OnStoreChanged));

    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions),
        typeof(IAppActions),
        typeof(TodayTokensRow),
        new PropertyMetadata(null, (owner, e) =>
            ((TodayTokensRow)owner).DetailsButton.Actions = (IAppActions?)e.NewValue));

    private readonly StoreSubscription _subscription;

    public TodayTokensRow()
    {
        InitializeComponent();
        _subscription = new StoreSubscription(this, Refresh);
    }

    public UsageStore? Store
    {
        get => (UsageStore?)GetValue(StoreProperty);
        set => SetValue(StoreProperty, value);
    }

    /// <summary>Opens the price pages. Without it the links are disabled.</summary>
    public IAppActions? Actions
    {
        get => (IAppActions?)GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    /// <summary>The button behind the line, to watch or close its panel.</summary>
    public TodayTokensButton Button => DetailsButton;

    private static void OnStoreChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var row = (TodayTokensRow)owner;
        var store = (UsageStore?)e.NewValue;
        row.DetailsButton.Store = store;
        row._subscription.Use(store);
    }

    private void Refresh()
    {
        if (Store is not { } store)
        {
            TotalText.Text = string.Empty;
            return;
        }

        var language = store.Settings.Language;
        var total = TodayTokenText.DisplayTotal(store.TodayTokens(), language);
        TotalText.Text = total;
        AutomationProperties.SetName(DetailsButton, $"{L10n.T("widget_today_tokens", language)}, {total}");
        AutomationProperties.SetHelpText(DetailsButton, L10n.T("today_tokens_details", language));
    }
}

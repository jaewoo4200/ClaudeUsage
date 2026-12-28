using System.Windows;
using ClaudeUsage.Core.Cost;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// Today's API cost estimate with its limits and price sources. It fills the width it gets and
/// grows as tall as its text. Set <see cref="Store"/> and <see cref="Actions"/>; the section
/// follows the store while it is on screen.
/// </summary>
public partial class TodayTokenCostSection : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty StoreProperty = DependencyProperty.Register(
        nameof(Store),
        typeof(UsageStore),
        typeof(TodayTokenCostSection),
        new PropertyMetadata(null, (owner, e) =>
            ((TodayTokenCostSection)owner)._subscription.Use((UsageStore?)e.NewValue)));

    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions),
        typeof(IAppActions),
        typeof(TodayTokenCostSection),
        new PropertyMetadata(null, (owner, _) => ((TodayTokenCostSection)owner).UpdateLinks()));

    public static readonly DependencyProperty IncludesClaudeProperty = DependencyProperty.Register(
        nameof(IncludesClaude),
        typeof(bool),
        typeof(TodayTokenCostSection),
        new PropertyMetadata(true, OnScopeChanged));

    public static readonly DependencyProperty IncludesCodexProperty = DependencyProperty.Register(
        nameof(IncludesCodex),
        typeof(bool),
        typeof(TodayTokenCostSection),
        new PropertyMetadata(true, OnScopeChanged));

    /// <summary>
    /// Bubbles up right before a price page opens, so that a popup around the section can close
    /// first and does not stay on top of the browser.
    /// </summary>
    public static readonly RoutedEvent LinkOpeningEvent = EventManager.RegisterRoutedEvent(
        nameof(LinkOpening),
        RoutingStrategy.Bubble,
        typeof(RoutedEventHandler),
        typeof(TodayTokenCostSection));

    private readonly StoreSubscription _subscription;

    public TodayTokenCostSection()
    {
        InitializeComponent();
        _subscription = new StoreSubscription(this, Refresh);
        UpdateLinks();
    }

    public event RoutedEventHandler LinkOpening
    {
        add => AddHandler(LinkOpeningEvent, value);
        remove => RemoveHandler(LinkOpeningEvent, value);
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

    /// <summary>False leaves Claude Code out, for example when only Codex history is shown.</summary>
    public bool IncludesClaude
    {
        get => (bool)GetValue(IncludesClaudeProperty);
        set => SetValue(IncludesClaudeProperty, value);
    }

    /// <summary>False leaves Codex out, for example when only Claude history is shown.</summary>
    public bool IncludesCodex
    {
        get => (bool)GetValue(IncludesCodexProperty);
        set => SetValue(IncludesCodexProperty, value);
    }

    private static void OnScopeChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e) =>
        ((TodayTokenCostSection)owner).Refresh();

    // The model goes to the inner root: a host may bind this control's own properties through
    // the DataContext it inherits.
    private void Refresh() => Root.DataContext = Store is { } store
        ? TodayTokenCostViewModel.From(store, IncludesClaude, IncludesCodex)
        : null;

    private void UpdateLinks()
    {
        OpenAILink.IsEnabled = Actions is not null;
        AnthropicLink.IsEnabled = Actions is not null;
    }

    private void OnOpenAIClick(object sender, RoutedEventArgs e) => Open(TokenCostPricing.OpenAIUrl);

    private void OnAnthropicClick(object sender, RoutedEventArgs e) => Open(TokenCostPricing.AnthropicUrl);

    private void Open(string address)
    {
        var actions = Actions;
        RaiseEvent(new RoutedEventArgs(LinkOpeningEvent, this));
        actions?.OpenWebPage(new Uri(address));
    }
}

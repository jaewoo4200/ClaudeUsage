using System.Windows;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// Today's tokens per provider and their estimated cost, 310 by 520. A host with less room sets
/// <see cref="FrameworkElement.MaxHeight"/>; the content scrolls. Set <see cref="Store"/> and
/// <see cref="Actions"/>; the view follows the store while it is on screen.
/// </summary>
public partial class TodayTokensView : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty StoreProperty = DependencyProperty.Register(
        nameof(Store),
        typeof(UsageStore),
        typeof(TodayTokensView),
        new PropertyMetadata(null, OnStoreChanged));

    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions),
        typeof(IAppActions),
        typeof(TodayTokensView),
        new PropertyMetadata(null, OnActionsChanged));

    private readonly StoreSubscription _subscription;

    public TodayTokensView()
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

    /// <summary>Moves the keyboard here, so arrow keys scroll and Tab reaches the links.</summary>
    internal void FocusContent() => Scroller.Focus();

    internal void ScrollToTop() => Scroller.ScrollToTop();

    private static void OnStoreChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e)
    {
        var view = (TodayTokensView)owner;
        var store = (UsageStore?)e.NewValue;
        view.CostSection.Store = store;
        view._subscription.Use(store);
    }

    private static void OnActionsChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e) =>
        ((TodayTokensView)owner).CostSection.Actions = (IAppActions?)e.NewValue;

    private void Refresh() => Root.DataContext = Store is { } store
        ? TodayTokensViewModel.From(store)
        : null;
}

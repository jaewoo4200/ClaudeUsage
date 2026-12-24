using System.ComponentModel;
using System.Windows;
using ClaudeUsage.Windows.Services;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>The row of buttons below the providers, in the order of the macOS dropdown.</summary>
internal partial class FlyoutFooter : UserControl, IDisposable
{
    private readonly SurfaceContext _context;

    public FlyoutFooter(SurfaceContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        InitializeComponent();
        TokensButton.Store = context.Store;
        TokensButton.Actions = context.Actions;
        Update();
        context.Store.Changed += OnStoreChanged;
        context.Settings.PropertyChanged += OnSettingChanged;
    }

    internal bool IsRefreshing => RefreshMark.IsRefreshing;

    public void Dispose()
    {
        _context.Store.Changed -= OnStoreChanged;
        _context.Settings.PropertyChanged -= OnSettingChanged;
        TokensButton.ClosePopup();
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Update();

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.FloatingWidgetVisible))
        {
            Update();
        }
    }

    private void Update()
    {
        var isWidgetVisible = _context.Settings.FloatingWidgetVisible;
        WidgetGlyph.Kind = isWidgetVisible ? FlyoutGlyphKind.HideWidget : FlyoutGlyphKind.ShowWidget;
        WidgetText.Text = L10n.T(isWidgetVisible ? "hide_widget" : "show_widget", _context.Settings.Language);
        System.Windows.Automation.AutomationProperties.SetName(WidgetButton, WidgetText.Text);
        RefreshMark.IsRefreshing = _context.Store.IsRefreshing;
        SignOutButton.Visibility = _context.Store.Claude.IsLoaded ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnToggleWidget(object sender, RoutedEventArgs e) => _context.Actions.ToggleWidgets();

    private void OnOpenHistory(object sender, RoutedEventArgs e) => _context.Actions.OpenHistory();

    private void OnOpenSettings(object sender, RoutedEventArgs e) => _context.Actions.OpenSettings();

    private void OnRefresh(object sender, RoutedEventArgs e) => _context.Actions.Refresh();

    private void OnSignOut(object sender, RoutedEventArgs e) => _context.Actions.DisconnectClaude();

    private void OnQuit(object sender, RoutedEventArgs e) => _context.Actions.Quit();
}

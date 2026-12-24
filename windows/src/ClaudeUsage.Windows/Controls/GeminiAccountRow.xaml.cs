using System.ComponentModel;
using System.Windows;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.ViewModels.Settings;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Controls;

/// <summary>Gemini in the account list of the settings: its plan, and the way to the connection window.</summary>
public partial class GeminiAccountRow : UserControl
{
    private readonly GeminiStatusContext _context;

    public GeminiAccountRow(GeminiStatusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        InitializeComponent();
        WeakEventManager<UsageStore, EventArgs>.AddHandler(
            context.Store, nameof(UsageStore.Changed), OnStoreChanged);

        // The theme decides how the plan is written.
        PropertyChangedEventManager.AddHandler(
            context.Store.Settings, OnThemeChanged, nameof(AppSettings.Theme));
        Refresh();
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Refresh();

    private void OnThemeChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var plan = AccountSettingsModel.PlanTextOf(_context.Store, UsageProvider.Gemini);
        PlanBadge.Plan = plan;
        SubscriptionText.Visibility = plan is null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnConnect(object sender, RoutedEventArgs e) => _context.Actions.OpenGeminiConnection();
}

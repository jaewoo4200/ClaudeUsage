using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using Orientation = System.Windows.Controls.Orientation;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>The overview at the bottom of the horizontal widget. It updates in place.</summary>
internal sealed class WidgetSummaryView : Decorator, IDisposable
{
    private readonly WidgetScope _scope;
    private readonly CountdownClock _clock;
    private readonly WidgetSummaryRow _headroom = new(WidgetGlyphs.Gauge("AccentBrush"), "widget_headroom");
    private readonly TextBlock _resetProvider = WidgetSummaryRow.CreateValue("TertiaryTextBrush");
    private readonly TextBlock _resetTime = WidgetSummaryRow.CreateValue();
    private readonly WidgetSummaryRow _nextReset;
    private readonly WidgetSummaryRow _resetPasses =
        new(WidgetGlyphs.Ticket("AccentSecondaryBrush"), "widget_reset_credits");

    private readonly WidgetSummaryRow _recent = new(WidgetGlyphs.Trend("SuccessBrush"), "widget_recent_activity");
    private readonly TodayTokensRow _tokens;
    private WidgetNextReset? _next;
    private ICountdownSubscription? _countdown;
    private bool _isDisposed;

    /// <param name="columns">Two while no companion stands beside the overview.</param>
    /// <param name="clock">Defaults to the clock shared by all windows of the UI thread.</param>
    public WidgetSummaryView(WidgetScope scope, int columns, CountdownClock? clock = null)
    {
        _scope = scope ?? throw new ArgumentNullException(nameof(scope));
        _clock = clock ?? CountdownClock.Shared;
        _nextReset = new WidgetSummaryRow(
            WidgetGlyphs.ClockReset("WarningBrush"), "widget_next_reset", _resetTime, CreateResetValue());
        _tokens = new TodayTokensRow { Store = scope.Store, Actions = scope.Context.Actions };
        AutomationProperties.SetAutomationId(this, "widget-summary");
        Child = new WidgetSummaryPanel
        {
            Columns = columns,
            Children = { _headroom, _nextReset, _resetPasses, _recent, _tokens },
        };
        _scope.Store.Changed += OnStoreChanged;
        _ = new SurfaceActivity(this, SetActive);
        Refresh();
    }

    /// <summary>Whether the token details are shown over the widget.</summary>
    public bool HasOpenDetails => _tokens.Button.IsOpen;

    internal bool IsCountingDown => _countdown is not null;

    internal string HeadroomText => _headroom.Value;

    internal string NextResetText => $"{_resetProvider.Text} {_resetTime.Text}".Trim();

    internal string? ResetPassText => _resetPasses.Visibility == Visibility.Visible ? _resetPasses.Value : null;

    internal string RecentText => _recent.Value;

    public void Dispose()
    {
        _isDisposed = true;
        _scope.Store.Changed -= OnStoreChanged;
        SetActive(false);
        _tokens.Button.ClosePopup();
        _tokens.Store = null;
    }

    private StackPanel CreateResetValue()
    {
        _resetTime.Margin = new Thickness(4, 0, 0, 0);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { _resetProvider, _resetTime },
        };
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Refresh();

    // The next reset is chosen here and not when it passes, so it reads "resetting" until new
    // readings arrive.
    private void Refresh()
    {
        var summary = WidgetSummary.From(_scope.Store, _scope.Context.Companion.Trend);
        _headroom.Value = summary.Headroom;
        _headroom.SetIconBrush(summary.Level switch
        {
            UsageLevel.Danger => "DangerBrush",
            UsageLevel.Warning => "WarningBrush",
            _ => "AccentBrush",
        });
        _resetPasses.Visibility = summary.ResetPasses is null ? Visibility.Collapsed : Visibility.Visible;
        _resetPasses.Value = summary.ResetPasses ?? string.Empty;
        _recent.Value = summary.RecentActivity;
        _next = summary.NextReset;
        _resetProvider.Text = _next?.ProviderName ?? string.Empty;
        _resetProvider.Visibility = _next is null ? Visibility.Collapsed : Visibility.Visible;
        if (_countdown is null)
        {
            _ = UpdateCountdown(_clock.Now);
        }
        else
        {
            _countdown.Refresh();
        }
    }

    private void SetActive(bool isActive)
    {
        _countdown?.Dispose();
        _countdown = isActive && !_isDisposed ? _clock.Subscribe(UpdateCountdown) : null;
    }

    private DateTimeOffset? UpdateCountdown(DateTimeOffset now)
    {
        _resetTime.Text = UsageCountdownFormatter.Format(
            _next?.ResetsAt,
            now,
            _next?.IsWeekly == true,
            L10n.T("resetting", _scope.Settings.Language));
        return UsageCountdownSchedule.Next(now, _next?.ResetsAt, _next?.IsWeekly == true, shortWeekly: false);
    }
}

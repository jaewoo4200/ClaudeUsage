using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>
/// All usage rows of one provider in the app's theme. It updates in place, runs its countdowns only
/// while it is visible, and follows theme, appearance, language and high contrast by itself.
/// </summary>
/// <remarks>
/// The glow of the Halo and Aura themes reaches up to about 30 beyond the rows. Do not clip it
/// closer than the edge of the flyout or of the widget card. Dispose the list when its window
/// closes.
/// </remarks>
public sealed class UsageMetricList : Decorator, IDisposable
{
    private readonly UsageStore _store;
    private readonly MetricDensity _density;
    private readonly CountdownClock _clock;
    private readonly UsageMetricListViewModel _model;
    private readonly SurfaceActivity _activity;
    private readonly StackPanel _panel = new();
    private ICountdownSubscription? _countdown;
    private double _layoutWidth;
    private bool _isBreakdownOpen;
    private bool _isDisposed;

    /// <param name="density">Regular for the flyout, compact for the widgets.</param>
    /// <param name="clock">Defaults to the clock shared by all windows of the UI thread.</param>
    public UsageMetricList(
        UsageStore store,
        UsageProvider provider,
        MetricDensity density,
        CountdownClock? clock = null)
    {
        DesignScope.FollowAppTheme(this);
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _density = density;
        _clock = clock ?? CountdownClock.Shared;
        _layoutWidth = density == MetricDensity.Regular ? GaugeStyle.DropdownWidth : GaugeStyle.WidgetWidth;
        _model = new UsageMetricListViewModel(store, provider);
        Child = _panel;
        Rebuild();
        _model.Refreshed += OnRefreshed;
        ((INotifyCollectionChanged)_model.Rows).CollectionChanged += OnRowsChanged;
        _store.Settings.PropertyChanged += OnSettingChanged;
        _activity = new SurfaceActivity(this, SetActive);
    }

    /// <summary>Compact only: the pointer entered the Claude 7-day row and it has a weekly mix.</summary>
    public event EventHandler? BreakdownHovered;

    /// <summary>Compact only: the pie button on the Claude 7-day row was pressed.</summary>
    public event EventHandler? BreakdownToggleRequested;

    public UsageProvider Provider => _model.Provider;

    public bool HasRows => _model.Rows.Count > 0;

    /// <summary>
    /// The width the gauge sizes are computed for: 318 in the flyout, 204 in a widget and 211 in a
    /// column of the horizontal widget.
    /// </summary>
    public double LayoutWidth
    {
        get => _layoutWidth;
        set
        {
            if (!_layoutWidth.Equals(value))
            {
                _layoutWidth = value;
                Rebuild();
            }
        }
    }

    /// <summary>
    /// Compact only: whether the widget shows its mix panel. The 7-day gauge then shows the mix
    /// colours and the pie button is highlighted.
    /// </summary>
    public bool IsBreakdownOpen
    {
        get => _isBreakdownOpen;
        set
        {
            _isBreakdownOpen = value;
            foreach (var row in Rows())
            {
                row.IsBreakdownOpen = value;
            }
        }
    }

    internal UsageMetricListViewModel Model => _model;

    internal bool IsCountingDown => _countdown is not null;

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _countdown?.Dispose();
        _countdown = null;
        _model.Refreshed -= OnRefreshed;
        ((INotifyCollectionChanged)_model.Rows).CollectionChanged -= OnRowsChanged;
        _store.Settings.PropertyChanged -= OnSettingChanged;
        _model.Dispose();
        RemoveRows();
    }

    internal IEnumerable<UsageMetricRow> Rows() => _panel.Children.Cast<UsageMetricRow>();

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == DesignScope.TokensProperty && _model is not null)
        {
            Rebuild();
        }
    }

    private void SetActive(bool isActive)
    {
        if (_isDisposed)
        {
            return;
        }

        _countdown?.Dispose();
        _countdown = isActive ? _clock.Subscribe(UpdateTimers) : null;
    }

    private DateTimeOffset? UpdateTimers(DateTimeOffset now) =>
        _model.UpdateTimers(now, DesignScope.GetTokens(this).UsesShortTimer);

    private void RefreshTimers()
    {
        if (_countdown is not null)
        {
            _countdown.Refresh();
        }
        else
        {
            _ = UpdateTimers(_clock.Now);
        }
    }

    private void OnRefreshed(object? sender, EventArgs e) => RefreshTimers();

    private void OnRowsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ArrangeRows();

    private void OnSettingChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Services.AppSettings.Language))
        {
            Rebuild();
        }
    }

    /// <summary>Creates every row again, because their arrangement depends on theme and width.</summary>
    private void Rebuild()
    {
        if (_isDisposed)
        {
            return;
        }

        RemoveRows();
        RefreshTimers();
        ArrangeRows();
    }

    /// <summary>Brings the row elements in line with the model and keeps the ones that still apply.</summary>
    private void ArrangeRows()
    {
        var tokens = DesignScope.GetTokens(this);
        var style = GaugeStyle.For(_density, _layoutWidth);
        for (var index = 0; index < _model.Rows.Count; index++)
        {
            var model = _model.Rows[index];
            var row = Rows().Skip(index).FirstOrDefault(candidate => ReferenceEquals(candidate.Row, model));
            if (row is null)
            {
                row = CreateRow(model, tokens, style);
                _panel.Children.Insert(index, row);
            }
            else if (!ReferenceEquals(_panel.Children[index], row))
            {
                _panel.Children.Remove(row);
                _panel.Children.Insert(index, row);
            }

            row.Margin = new Thickness(0, index == 0 ? 0 : RowSpacing(tokens, style), 0, 0);
        }

        RemoveRows(from: _model.Rows.Count);
    }

    private UsageMetricRow CreateRow(UsageMetricRowViewModel model, DesignTokens tokens, GaugeStyle style)
    {
        var row = new UsageMetricRow(model, tokens, style, _store.Settings.Language)
        {
            IsBreakdownOpen = _isBreakdownOpen,
        };
        row.BreakdownHovered += (_, _) => BreakdownHovered?.Invoke(this, EventArgs.Empty);
        row.BreakdownToggleRequested += (_, _) => BreakdownToggleRequested?.Invoke(this, EventArgs.Empty);
        return row;
    }

    private void RemoveRows(int from = 0)
    {
        foreach (var row in Rows().Skip(from).ToArray())
        {
            row.Detach();
            _panel.Children.Remove(row);
        }
    }

    private static double RowSpacing(DesignTokens tokens, GaugeStyle style) =>
        tokens.IsLegacy ? (style.IsWidget ? 8 : 10) : style.RowSpacing;
}

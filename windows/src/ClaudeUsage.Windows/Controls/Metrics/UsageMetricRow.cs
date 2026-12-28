using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using MediaBrushes = System.Windows.Media.Brushes;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>
/// One limit in the current theme. In the flyout, pointing at the row or pressing its button shows
/// the weekly mix below it; in a widget the row only reports those two gestures to its owner.
/// </summary>
internal sealed class UsageMetricRow : Border
{
    /// <summary>
    /// The flyout grows upwards when a mix opens, which can briefly move the row away from the
    /// pointer. Closing waits this long and then looks again.
    /// </summary>
    internal static readonly TimeSpan HoverCloseDelay = TimeSpan.FromMilliseconds(150);

    private readonly DesignTokens _tokens;
    private readonly GaugeStyle _style;
    private readonly AppLanguage _language;
    private readonly MetricLabel _label;
    private readonly MetricLayout _layout;
    private readonly StackPanel _content;
    private DispatcherTimer? _closeTimer;
    private BreakdownLegend? _legend;
    private (object? Breakdown, double Utilization) _legendSource;
    private bool _isBreakdownOpen;

    public UsageMetricRow(
        UsageMetricRowViewModel row,
        DesignTokens tokens,
        GaugeStyle style,
        AppLanguage language)
    {
        Row = row;
        _tokens = tokens;
        _style = style;
        _language = language;
        _label = new MetricLabel(tokens, style, language);
        _label.PinnedChanged += (_, isPinned) => Row.IsPinned = isPinned;
        _label.BreakdownToggleRequested += (_, _) => BreakdownToggleRequested?.Invoke(this, EventArgs.Empty);
        _layout = MetricLayout.Create(tokens, style, language, _label);
        _content = new StackPanel { Children = { _layout.Root } };
        Child = _content;
        Background = MediaBrushes.Transparent;
        AutomationProperties.SetAutomationId(this, $"metric-{row.Id}");
        row.PropertyChanged += OnRowChanged;
        Update();
    }

    /// <summary>The pointer entered a widget row that has a weekly mix.</summary>
    public event EventHandler? BreakdownHovered;

    /// <summary>The pie button of a widget row was pressed.</summary>
    public event EventHandler? BreakdownToggleRequested;

    public UsageMetricRowViewModel Row { get; }

    /// <summary>Whether the widget that owns this row currently shows its mix panel.</summary>
    public bool IsBreakdownOpen
    {
        get => _isBreakdownOpen;
        set
        {
            if (_isBreakdownOpen != value)
            {
                _isBreakdownOpen = value;
                Update();
            }
        }
    }

    private bool IsOpen => _style.IsWidget ? _isBreakdownOpen && Row.Breakdown is not null : Row.IsOpen;

    public void Detach()
    {
        Row.PropertyChanged -= OnRowChanged;
        _closeTimer?.Stop();
    }

    /// <summary>Closes the mix unless the pointer is back on the row.</summary>
    internal void EndHoverIfPointerLeft()
    {
        _closeTimer?.Stop();
        Row.IsHovering = IsMouseOver;
    }

    protected override void OnMouseEnter(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        if (!_style.IsWidget)
        {
            _closeTimer?.Stop();
            Row.IsHovering = true;
        }
        else if (Row.Breakdown is not null)
        {
            BreakdownHovered?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnMouseLeave(System.Windows.Input.MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (_style.IsWidget)
        {
            return;
        }

        if (Row.Breakdown is null)
        {
            Row.IsHovering = false;
            return;
        }

        if (_closeTimer is null)
        {
            _closeTimer = new DispatcherTimer { Interval = HoverCloseDelay };
            _closeTimer.Tick += (_, _) => EndHoverIfPointerLeft();
        }

        _closeTimer.Stop();
        _closeTimer.Start();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RowPeer(this);

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e) => Update();

    private void Update()
    {
        var isOpen = IsOpen;
        _label.Update(Row, isOpen);
        _layout.Update(Row, isOpen ? GaugeSegment.From(Row.Breakdown, _tokens.IsDark) : null);
        UpdateLegend(isOpen && !_style.IsWidget);
    }

    private void UpdateLegend(bool isShown)
    {
        var source = isShown ? (Row.Breakdown, Row.Utilization) : default((object? Breakdown, double Utilization));
        if (source == _legendSource)
        {
            return;
        }

        _legendSource = source;
        _content.Children.Remove(_legend);
        _legend = null;
        if (isShown && Row.Breakdown is { } breakdown)
        {
            _legend = new BreakdownLegend(breakdown, Row.Utilization, _tokens, _language);
            _legend.Margin = new Thickness(0, _style.InnerSpacing + BreakdownLegend.TopPadding, 0, 0);
            _content.Children.Add(_legend);
        }
    }

    private sealed class RowPeer(UsageMetricRow owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetClassNameCore() => nameof(UsageMetricRow);

        protected override string GetNameCore()
        {
            var row = ((UsageMetricRow)Owner).Row;
            return $"{row.Title}, {row.PercentText}%, {row.TimerText}";
        }

        protected override bool IsControlElementCore() => true;
    }
}

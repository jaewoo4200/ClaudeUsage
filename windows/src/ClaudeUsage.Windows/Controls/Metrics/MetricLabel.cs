using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>The name of a limit, with the button for the weekly mix when the row has one.</summary>
internal sealed class MetricLabel : Grid
{
    private const double SmallestScale = 0.75;
    private const double PieWidth = 20;
    private const double PieHeight = 16;

    /// <summary>The pie has empty space around it, and the title is right beside it.</summary>
    private const double PieRingReach = 1;

    private readonly DesignTokens _tokens;
    private readonly GaugeStyle _style;
    private readonly AppLanguage _language;
    private readonly TextBlock _title;
    private BreakdownToggle? _toggle;
    private System.Windows.Controls.Button? _pie;
    private bool? _isPieOpen;

    public MetricLabel(DesignTokens tokens, GaugeStyle style, AppLanguage language)
    {
        _tokens = tokens;
        _style = style;
        _language = language;
        _title = UiText.Create(FontSizeOf(tokens, style), FontWeights.SemiBold, tokens.GaugeCaption);
        var title = new TextFitter(_title, tokens.IsLegacy ? 2 : 1, tokens.IsLegacy ? SmallestScale : 1)
        {
            VerticalAlignment = VerticalAlignment.Center,
        };
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        Children.Add(title);
        ApplyHeight();
    }

    /// <summary>The flyout's Mix button was switched on or off.</summary>
    public event EventHandler<bool>? PinnedChanged;

    /// <summary>The widget's pie button was pressed.</summary>
    public event EventHandler? BreakdownToggleRequested;

    public static double FontSizeOf(DesignTokens tokens, GaugeStyle style)
    {
        if (tokens.IsLegacy)
        {
            return style.IsWidget ? (tokens.Theme == ThemeKind.Daangn ? 11 : 10) : 13;
        }

        return tokens.Theme == ThemeKind.Donut ? style.DonutLabelSize : style.BarLabelSize;
    }

    public void Update(UsageMetricRowViewModel row, bool isOpen)
    {
        _title.Text = row.Title;
        if (row.Breakdown is null)
        {
            RemoveButtons();
        }
        else if (_style.IsWidget)
        {
            ShowPie(isOpen);
        }
        else
        {
            ShowToggle(isOpen, row.IsPinned);
        }
    }

    private void ApplyHeight()
    {
        if (_tokens.Theme == ThemeKind.Donut)
        {
            MinHeight = _style.DonutLabelHeight;
        }
        else if (!_tokens.IsLegacy)
        {
            Height = _style.BarLabelHeight;
        }
    }

    private void ShowToggle(bool isOpen, bool isPinned)
    {
        if (_toggle is null)
        {
            _toggle = new BreakdownToggle(_tokens, _language) { Margin = new Thickness(_style.InnerSpacing, 0, 0, 0) };
            _toggle.PinnedChanged += (_, isPinned) => PinnedChanged?.Invoke(this, isPinned);
            SetColumn(_toggle, 1);
            Children.Add(_toggle);
        }

        _toggle.Show(isOpen, isPinned);
    }

    private void ShowPie(bool isOpen)
    {
        if (_pie is null)
        {
            _pie = new System.Windows.Controls.Button
            {
                Template = BreakdownToggle.BareTemplate(typeof(System.Windows.Controls.Button), PieRingReach),
                FocusVisualStyle = null,
                Width = PieWidth,
                Height = PieHeight,
                Margin = new Thickness(_style.InnerSpacing, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = L10n.T("breakdown_toggle_help", _language),
            };
            AutomationProperties.SetName(_pie, L10n.T("breakdown_toggle_help", _language));
            AutomationProperties.SetAutomationId(_pie, "breakdown-toggle");
            _pie.Click += (_, _) => BreakdownToggleRequested?.Invoke(this, EventArgs.Empty);
            SetColumn(_pie, 1);
            Children.Add(_pie);
        }

        if (_isPieOpen != isOpen)
        {
            _isPieOpen = isOpen;
            _pie.Content = GaugeGlyphs.Pie(isOpen ? _tokens.Accent : _tokens.TextSecondary);
        }
    }

    private void RemoveButtons()
    {
        Children.Remove(_toggle);
        Children.Remove(_pie);
        _toggle = null;
        _pie = null;
        _isPieOpen = null;
    }
}

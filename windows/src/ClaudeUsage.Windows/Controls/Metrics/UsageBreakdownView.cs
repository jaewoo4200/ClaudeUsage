using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using MediaColor = System.Windows.Media.Color;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>
/// The Claude weekly mix as one bar and a list of services. The compact form belongs in the
/// widgets, the full form has one bar per service.
/// </summary>
public sealed class UsageBreakdownView : Decorator
{
    private const double FullServiceBarHeight = 4;

    private readonly bool _isCompact;
    private readonly bool _includesProvider;
    private readonly bool _showsTitle;
    private ClaudeUsageBreakdown? _breakdown;
    private AppLanguage _language;

    /// <param name="includesProvider">Names Claude in the title, for places without a header.</param>
    public UsageBreakdownView(bool isCompact = true, bool includesProvider = false, bool showsTitle = true)
    {
        _isCompact = isCompact;
        _includesProvider = includesProvider;
        _showsTitle = showsTitle;
        AutomationProperties.SetAutomationId(this, "claude-weekly-breakdown");
        DesignScope.FollowAppTheme(this);
    }

    public void Show(ClaudeUsageBreakdown? breakdown, AppLanguage language)
    {
        if (ReferenceEquals(_breakdown, breakdown) && _language == language)
        {
            return;
        }

        _breakdown = breakdown;
        _language = language;
        ToolTip = L10n.T("breakdown_explanation", language);
        AutomationProperties.SetHelpText(this, L10n.T("breakdown_explanation", language));
        Rebuild();
    }

    /// <summary>The colour of a service. The original themes start with their own accent.</summary>
    internal static MediaColor ColorOf(string key, DesignTokens tokens)
    {
        if (tokens.IsHighContrast)
        {
            return tokens.TextPrimary;
        }

        if (!tokens.IsLegacy)
        {
            return GaugePalette.Segment(key, tokens.IsDark);
        }

        return key switch
        {
            "claude_code" => tokens.Accent,
            "chat" => ColorHex.Rgb(0x2994AB),
            "cowork" => ColorHex.Rgb(0x7A75C7),
            _ => tokens.TextTertiary,
        };
    }

    /// <summary>At most one decimal and none for whole numbers, like the server's own values.</summary>
    internal static string PercentText(double percent, AppLanguage language) =>
        Math.Round(percent, 1, MidpointRounding.ToEven).ToString("0.#", L10n.Culture(language)) + "%";

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == DesignScope.TokensProperty)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        if (_breakdown is null)
        {
            Child = null;
            return;
        }

        var tokens = DesignScope.GetTokens(this);
        var spacing = _isCompact ? 7 : 10;
        var stack = new StackPanel { Children = { CreateHeading(tokens), CreateBar(tokens, _breakdown, spacing) } };
        if (_isCompact)
        {
            stack.Children.Add(CreateGrid(tokens, _breakdown, spacing));
        }
        else
        {
            AddServiceBars(stack, tokens, _breakdown, spacing);
        }

        Child = stack;
    }

    private StackPanel CreateHeading(DesignTokens tokens)
    {
        var heading = new StackPanel();
        if (_showsTitle)
        {
            var key = _includesProvider ? "breakdown_claude_title" : "breakdown_title";
            var title = UiText.Create(
                _isCompact ? 11 : 13,
                FontWeights.Bold,
                tokens.TextPrimary,
                L10n.T(key, _language));
            title.Margin = new Thickness(0, 0, 0, 3);
            heading.Children.Add(title);
        }

        var caption = UiText.Create(_isCompact ? 9 : 11, FontWeights.Normal, tokens.TextTertiary);
        caption.TextWrapping = TextWrapping.Wrap;
        WholeWordText.SetText(caption, L10n.T("breakdown_share", _language));
        heading.Children.Add(caption);
        return heading;
    }

    private CompositionBar CreateBar(DesignTokens tokens, ClaudeUsageBreakdown breakdown, double spacing) => new(
        [.. breakdown.Rows.Select(row => new GaugeSegment(row.Key, row.Percent, ColorOf(row.Key, tokens)))],
        tokens)
    {
        Height = _isCompact ? 7 : 9,
        Margin = new Thickness(0, spacing, 0, 0),
    };

    private Grid CreateGrid(DesignTokens tokens, ClaudeUsageBreakdown breakdown, double spacing)
    {
        const double Gap = 8;
        const double RowGap = 6;
        var grid = new Grid { Margin = new Thickness(0, spacing, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Gap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var index = 0; index < breakdown.Rows.Count; index++)
        {
            if (index % 2 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            var cell = CreateLegend(tokens, breakdown.Rows[index]);
            cell.Margin = new Thickness(0, index < 2 ? 0 : RowGap, 0, 0);
            Grid.SetRow(cell, index / 2);
            Grid.SetColumn(cell, index % 2 * 2);
            grid.Children.Add(cell);
        }

        return grid;
    }

    private void AddServiceBars(
        StackPanel stack,
        DesignTokens tokens,
        ClaudeUsageBreakdown breakdown,
        double spacing)
    {
        foreach (var row in breakdown.Rows)
        {
            var legend = CreateLegend(tokens, row);
            legend.Margin = new Thickness(0, spacing, 0, 0);
            stack.Children.Add(legend);
            stack.Children.Add(new CompositionBar(
                [new GaugeSegment(row.Key, row.Percent, ColorOf(row.Key, tokens))],
                tokens)
            {
                Height = FullServiceBarHeight,
                IsCapsule = true,
                Margin = new Thickness(0, 5, 0, 0),
            });
        }

        if (breakdown.AsOf is { } asOf)
        {
            var time = asOf.ToLocalTime().ToString("t", L10n.Culture(_language));
            var text = UiText.Create(
                10,
                FontWeights.Normal,
                tokens.TextTertiary,
                L10n.T("breakdown_as_of", _language) + " " + time);
            text.Margin = new Thickness(0, spacing, 0, 0);
            stack.Children.Add(text);
        }
    }

    private DockPanel CreateLegend(DesignTokens tokens, ClaudeUsageBreakdownRow row)
    {
        const double DotSize = 5;
        const double Spacing = 4;
        var size = _isCompact ? 10d : 11d;
        var name = UiText.Create(size, FontWeights.Normal, tokens.TextSecondary);
        name.TextWrapping = TextWrapping.Wrap;
        WholeWordText.SetText(name, GaugeSegment.ServiceName(row, _language, _isCompact));
        var percent = UiText.Create(
            size,
            FontWeights.SemiBold,
            tokens.TextPrimary,
            PercentText(row.Percent, _language));
        percent.Margin = new Thickness(Spacing, 0, 0, 0);
        // The dot stands on the baseline of the name.
        var dot = new Ellipse
        {
            Width = DotSize,
            Height = DotSize,
            Fill = ColorOf(row.Key, tokens).ToBrush(),
            Margin = new Thickness(0, UiText.Baseline(size) - DotSize, Spacing, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        DockPanel.SetDock(dot, Dock.Left);
        DockPanel.SetDock(percent, Dock.Right);
        return new DockPanel { Children = { dot, percent, name } };
    }

    /// <summary>Consecutive coloured parts on the muted accent, cut to rounded corners.</summary>
    private sealed class CompositionBar(IReadOnlyList<GaugeSegment> segments, DesignTokens tokens) : FrameworkElement
    {
        public bool IsCapsule { get; init; }

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            var bounds = new Rect(RenderSize);
            var radius = IsCapsule
                ? bounds.Height / 2
                : tokens.Theme is ThemeKind.Hybrid or ThemeKind.Aura ? 2 : 4;
            drawingContext.PushClip(new RectangleGeometry(bounds, radius, radius));
            drawingContext.DrawRectangle(tokens.AccentMuted.ToBrush(), null, bounds);
            var isFirst = true;
            foreach (var (segment, start, length) in GaugeSegment.Spread(segments, bounds.Width))
            {
                // Without colours of their own, the parts need a visible gap.
                var gap = tokens.IsHighContrast && !isFirst ? Math.Min(1, length) : 0;
                drawingContext.DrawRectangle(
                    segment.Color.ToBrush(),
                    null,
                    new Rect(start + gap, 0, length - gap, bounds.Height));
                isFirst = false;
            }

            drawingContext.Pop();
        }
    }
}

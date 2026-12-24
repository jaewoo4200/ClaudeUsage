using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>The arrangement of one row in one theme. Elements are created once and then updated.</summary>
internal abstract class MetricLayout
{
    protected MetricLayout(DesignTokens tokens, GaugeStyle style)
    {
        Tokens = tokens;
        Style = style;
    }

    public abstract FrameworkElement Root { get; }

    protected DesignTokens Tokens { get; }

    protected GaugeStyle Style { get; }

    public abstract void Update(UsageMetricRowViewModel row, IReadOnlyList<GaugeSegment>? segments);

    public static MetricLayout Create(
        DesignTokens tokens,
        GaugeStyle style,
        AppLanguage language,
        MetricLabel label) => tokens.Theme switch
        {
            ThemeKind.Donut => new DonutLayout(tokens, style, label),
            ThemeKind.Halo or ThemeKind.Aura => new BarLayout(tokens, style, label),
            _ when style.IsWidget => new LegacyCompactLayout(tokens, style, label),
            _ => new LegacyCardLayout(tokens, style, language, label),
        };

    protected static ColumnDefinition Star() => new() { Width = new GridLength(1, GridUnitType.Star) };

    protected static ColumnDefinition Auto() => new() { Width = GridLength.Auto };

    protected static ColumnDefinition Fixed(double width) => new() { Width = new GridLength(width) };
}

/// <summary>Label and large remaining time, the donut, and the percentage in a fixed column.</summary>
internal sealed class DonutLayout : MetricLayout
{
    private const double PercentLeading = 8;

    private readonly Grid _root = new();
    private readonly GaugeTextElement _timer;
    private readonly DonutGauge _donut;
    private readonly GaugeTextElement _percent;

    public DonutLayout(DesignTokens tokens, GaugeStyle style, MetricLabel label)
        : base(tokens, style)
    {
        _timer = new GaugeTextElement
        {
            Height = style.DonutTimerCap,
            Margin = new Thickness(0, style.InnerSpacing, 0, 0),
        };
        _donut = new DonutGauge { Width = style.DonutDiameter, Height = style.DonutDiameter };
        _percent = new GaugeTextElement
        {
            IsRightAligned = true,
            Width = style.PercentColumnWidth,
            Height = style.DonutDiameter,
            Margin = new Thickness(PercentLeading, 0, 0, 0),
        };
        var left = new StackPanel
        {
            Margin = new Thickness(0, 0, style.DonutMetaGap, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Children = { label, _timer },
        };
        _root.ColumnDefinitions.Add(Star());
        _root.ColumnDefinitions.Add(Auto());
        _root.ColumnDefinitions.Add(Auto());
        Grid.SetColumn(_donut, 1);
        Grid.SetColumn(_percent, 2);
        _root.Children.Add(left);
        _root.Children.Add(_donut);
        _root.Children.Add(_percent);
    }

    public override FrameworkElement Root => _root;

    public override void Update(UsageMetricRowViewModel row, IReadOnlyList<GaugeSegment>? segments)
    {
        var fades = !Tokens.IsHighContrast;
        _timer.Show(GaugeText.Timer(row.TimerText, Style.DonutTimerCap), row.TimerText, Tokens.TextPrimary, fades);
        _donut.Reading = new GaugeReading(row.Utilization, row.TimerText, segments);
        var ink = Tokens.IsHighContrast
            ? Tokens.TextPrimary
            : GaugePalette.Colors(ThemeKind.Donut, row.Level, Tokens.IsDark).Ink;
        _percent.Show(GaugeText.Percent(row.Utilization, Style.PercentCap), row.PercentText + "%", ink, fades);
    }
}

/// <summary>A small label above a halo bar or an aura.</summary>
internal sealed class BarLayout : MetricLayout
{
    private readonly StackPanel _root;
    private readonly GaugeElement _gauge;

    public BarLayout(DesignTokens tokens, GaugeStyle style, MetricLabel label)
        : base(tokens, style)
    {
        _gauge = tokens.Theme == ThemeKind.Halo
            ? new HaloBar { CornerRadius = style.BarCornerRadius }
            : new AuraGauge();
        _gauge.Height = style.BarHeight;
        _gauge.Margin = new Thickness(0, style.BarLabelGap, 0, 0);
        _root = new StackPanel { Children = { label, _gauge } };
    }

    public override FrameworkElement Root => _root;

    public override void Update(UsageMetricRowViewModel row, IReadOnlyList<GaugeSegment>? segments)
    {
        if (_gauge is AuraGauge aura)
        {
            aura.TimerInkStart = UiText.LeadingInk(row.Title, Style.BarLabelSize);
        }

        _gauge.Reading = new GaugeReading(row.Utilization, row.TimerText, segments);
    }
}

/// <summary>The cards of the three original themes in the flyout.</summary>
internal sealed class LegacyCardLayout : MetricLayout
{
    private const double TimerSize = 11;
    private const double TimerGap = 8;
    private const double RingSize = 56;
    private const double RingLine = 6;
    private const double RingGap = 14;

    private readonly AppLanguage _language;
    private readonly Border _root;
    private readonly TextBlock _timer;
    private readonly TextBlock _number;
    private readonly TextBlock? _verdict;
    private readonly CommentLine? _comment;
    private readonly GaugeElement _gauge;

    public LegacyCardLayout(DesignTokens tokens, GaugeStyle style, AppLanguage language, MetricLabel label)
        : base(tokens, style)
    {
        _language = language;
        var isRing = tokens.Theme == ThemeKind.Daangn;
        var isHybrid = tokens.Theme == ThemeKind.Hybrid;
        _timer = UiText.Create(
            TimerSize,
            tokens.Theme == ThemeKind.Toss ? FontWeights.Normal : FontWeights.SemiBold,
            tokens.TextTertiary);
        _number = LegacyParts.Number(tokens, isRing ? 22 : isHybrid ? 26 : 32);
        _verdict = isHybrid ? UiText.Create(TimerSize, FontWeights.Normal, tokens.TextTertiary) : null;
        _comment = isRing ? new CommentLine(tokens) { Margin = new Thickness(0, 4, 0, 0) } : null;
        var body = new StackPanel { Children = { LegacyParts.LabelLine(label, _timer, TimerGap) } };
        if (isRing)
        {
            _gauge = new UsageRing { Width = RingSize, Height = RingSize, LineWidth = RingLine };
            body.Children.Add(RingBody(_comment!));
        }
        else
        {
            _gauge = new UsageBar { Height = isHybrid ? 8 : 6, Margin = new Thickness(0, 10, 0, 0) };
            var line = LegacyParts.NumberLine(tokens, _number, signSize: 14, _verdict);
            line.Margin = new Thickness(0, 10, 0, 0);
            body.Children.Add(line);
            body.Children.Add(_gauge);
        }

        _root = new Border
        {
            Padding = new Thickness(isHybrid ? 14 : 16),
            Background = tokens.BackgroundSecondary.ToBrush(),
            CornerRadius = new CornerRadius(tokens.CornerCard),
            Child = body,
        };
        if (tokens.IsHighContrast)
        {
            // Without its own surface colour the card needs an outline.
            _root.BorderBrush = tokens.Border.ToBrush();
            _root.BorderThickness = new Thickness(1);
        }
    }

    public override FrameworkElement Root => _root;

    public override void Update(UsageMetricRowViewModel row, IReadOnlyList<GaugeSegment>? segments)
    {
        _timer.Text = row.TimerText;
        _number.Text = row.PercentText;
        _gauge.Reading = new GaugeReading(row.Utilization, row.TimerText);
        var remark = UsageComment.For(Tokens.Theme, row.Utilization, row.IsWeekly, _language);
        _comment?.Show(remark);
        if (_verdict is not null)
        {
            _verdict.Text = remark;
        }
    }

    private Grid RingBody(CommentLine comment)
    {
        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { LegacyParts.NumberLine(Tokens, _number, signSize: 14, trailing: null), comment },
        };
        var grid = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        grid.ColumnDefinitions.Add(Fixed(RingSize + RingGap));
        grid.ColumnDefinitions.Add(Star());
        _gauge.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetColumn(text, 1);
        grid.Children.Add(_gauge);
        grid.Children.Add(text);
        return grid;
    }
}

/// <summary>The rows of the three original themes in the widgets.</summary>
internal sealed class LegacyCompactLayout : MetricLayout
{
    private const double Spacing = 6;
    private const double RingSize = 48;
    private const double RingLine = 5;
    private const double RingGap = 12;
    private const double SignSize = 12;
    private const double TimerSmallestScale = 0.8;
    private const double TimerGap = 4;

    private readonly FrameworkElement _root;
    private readonly TextBlock _timer;
    private readonly TextBlock? _number;
    private readonly GaugeElement _gauge;

    public LegacyCompactLayout(DesignTokens tokens, GaugeStyle style, MetricLabel label)
        : base(tokens, style)
    {
        switch (tokens.Theme)
        {
            case ThemeKind.Daangn:
                _timer = UiText.Create(13, FontWeights.Bold, tokens.TextPrimary);
                _gauge = new UsageRing { Width = RingSize, Height = RingSize, LineWidth = RingLine };
                _root = RingRow(label);
                break;
            case ThemeKind.Hybrid:
                _timer = UiText.Create(11, FontWeights.Bold, tokens.TextPrimary);
                _number = LegacyParts.Number(tokens, 20);
                _gauge = new UsageBar { Height = 7 };
                _root = Stack(
                    LegacyParts.LabelLine(label, Fit(_timer), TimerGap),
                    LegacyParts.NumberLine(tokens, _number, SignSize, trailing: null),
                    _gauge);
                break;
            default:
                _timer = UiText.Create(10, FontWeights.Normal, tokens.TextTertiary);
                _number = LegacyParts.Number(tokens, 22);
                _gauge = new UsageBar { Height = 5 };
                _root = Stack(
                    LegacyParts.NumberLine(tokens, _number, SignSize, Fit(_timer)),
                    label,
                    _gauge);
                break;
        }
    }

    public override FrameworkElement Root => _root;

    public override void Update(UsageMetricRowViewModel row, IReadOnlyList<GaugeSegment>? segments)
    {
        _timer.Text = row.TimerText;
        if (_number is not null)
        {
            _number.Text = row.PercentText;
        }

        _gauge.Reading = new GaugeReading(row.Utilization, row.TimerText);
    }

    private static TextFitter Fit(TextBlock timer) => new(timer, maximumLines: 1, TimerSmallestScale);

    private static StackPanel Stack(params FrameworkElement[] parts)
    {
        var stack = new StackPanel();
        foreach (var part in parts)
        {
            part.Margin = new Thickness(0, stack.Children.Count == 0 ? 0 : Spacing, 0, 0);
            stack.Children.Add(part);
        }

        return stack;
    }

    private Grid RingRow(MetricLabel label)
    {
        var timer = Fit(_timer);
        timer.Margin = new Thickness(0, 2, 0, 0);
        timer.HorizontalAlignment = HorizontalAlignment.Left;
        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { label, timer },
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(Fixed(RingSize + RingGap));
        grid.ColumnDefinitions.Add(Star());
        _gauge.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetColumn(text, 1);
        grid.Children.Add(_gauge);
        grid.Children.Add(text);
        return grid;
    }
}

/// <summary>Pieces shared by the cards and the compact rows of the original themes.</summary>
internal static class LegacyParts
{
    /// <summary>macOS uses 2, but its digits carry about one more point of space at their right.</summary>
    private const double SignGap = 3;

    public static TextBlock Number(DesignTokens tokens, double fontSize) => UiText.Create(
        fontSize,
        tokens.Theme == ThemeKind.Toss ? FontWeights.Bold : FontWeights.ExtraBold,
        tokens.TextPrimary);

    public static Grid LabelLine(MetricLabel label, FrameworkElement timer, double gap)
    {
        var line = new Grid();
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        timer.Margin = new Thickness(gap, 0, 0, 0);
        timer.VerticalAlignment = VerticalAlignment.Center;
        label.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(timer, 1);
        line.Children.Add(label);
        line.Children.Add(timer);
        return line;
    }

    /// <summary>The number and a smaller "%" on one baseline, and optionally a text at the right.</summary>
    public static BaselinePanel NumberLine(
        DesignTokens tokens,
        TextBlock number,
        double signSize,
        FrameworkElement? trailing)
    {
        var line = new BaselinePanel { Spacing = SignGap, HasTrailingChild = trailing is not null };
        line.Children.Add(number);
        line.Children.Add(UiText.Create(signSize, FontWeights.SemiBold, tokens.TextTertiary, "%"));
        if (trailing is not null)
        {
            line.Children.Add(trailing);
        }

        return line;
    }
}

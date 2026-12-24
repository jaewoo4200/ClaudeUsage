using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>The services behind the Claude weekly value, listed in two columns below its row.</summary>
internal sealed class BreakdownLegend : StackPanel
{
    /// <summary>Extra room above the legend, on top of the spacing inside a row.</summary>
    public const double TopPadding = 2;

    private const double FontSizeInFlyout = 12;
    private const double SwatchSize = 10;
    private const double SwatchRadius = 2;
    private const double ColumnGap = 12;
    private const double RowGap = 3;

    public BreakdownLegend(
        ClaudeUsageBreakdown breakdown,
        double utilization,
        DesignTokens tokens,
        AppLanguage language)
    {
        var explanation = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 280 };
        WholeWordText.SetText(explanation, L10n.T("breakdown_explanation", language));
        ToolTip = new System.Windows.Controls.ToolTip { Content = explanation };
        AutomationProperties.SetAutomationId(this, "claude-weekly-breakdown");
        AutomationProperties.SetHelpText(this, L10n.T("breakdown_explanation", language));
        if (tokens.Theme is ThemeKind.Daangn or ThemeKind.Donut)
        {
            var caption = UiText.Create(
                FontSizeInFlyout,
                FontWeights.Normal,
                tokens.GaugeCaption,
                L10n.Format("breakdown_of_week", language, UsageStore.RoundedPercent(utilization)));
            caption.Margin = new Thickness(0, 0, 0, 4);
            Children.Add(caption);
        }

        Children.Add(CreateGrid(breakdown, tokens, language));
    }

    private static Grid CreateGrid(ClaudeUsageBreakdown breakdown, DesignTokens tokens, AppLanguage language)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ColumnGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var denominator = GaugeSegment.Denominator(breakdown.Rows.Select(row => row.Percent));
        for (var index = 0; index < breakdown.Rows.Count; index++)
        {
            if (index % 2 == 0)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            var row = breakdown.Rows[index];
            var cell = CreateCell(row, row.Percent / denominator * 100, tokens, language);
            cell.Margin = new Thickness(0, index < 2 ? 0 : RowGap, 0, 0);
            Grid.SetRow(cell, index / 2);
            Grid.SetColumn(cell, index % 2 * 2);
            grid.Children.Add(cell);
        }

        return grid;
    }

    private static DockPanel CreateCell(
        ClaudeUsageBreakdownRow row,
        double share,
        DesignTokens tokens,
        AppLanguage language)
    {
        var swatch = new System.Windows.Shapes.Rectangle
        {
            Width = SwatchSize,
            Height = SwatchSize,
            RadiusX = SwatchRadius,
            RadiusY = SwatchRadius,
            Fill = SegmentColor(row.Key, tokens).ToBrush(),
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var percent = UiText.Create(
            FontSizeInFlyout,
            FontWeights.Bold,
            tokens.TextPrimary,
            UsageStore.RoundedPercent(share) + "%");
        percent.Margin = new Thickness(4, 0, 0, 0);
        var name = UiText.Create(
            FontSizeInFlyout,
            FontWeights.Normal,
            tokens.TextSecondary,
            GaugeSegment.ServiceName(row, language));
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        DockPanel.SetDock(swatch, Dock.Left);
        DockPanel.SetDock(percent, Dock.Right);
        return new DockPanel { Children = { swatch, percent, name } };
    }

    private static System.Windows.Media.Color SegmentColor(string key, DesignTokens tokens) =>
        tokens.IsHighContrast ? tokens.TextPrimary : GaugePalette.Segment(key, tokens.IsDark);
}

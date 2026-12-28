using System.Windows.Media;
using ClaudeUsage.Windows.Design;

namespace ClaudeUsage.Windows.Tests;

public sealed class GaugeStyleTests
{
    [Theory]
    [InlineData(MetricDensity.Regular, 318, 36, 119)]
    [InlineData(MetricDensity.Compact, 204, 24, 74)]
    [InlineData(MetricDensity.Compact, 211, 24, 81)]
    public void BarsAndPercentColumnsHaveTheMacSizes(
        MetricDensity density,
        double width,
        double barHeight,
        double percentColumn)
    {
        var style = GaugeStyle.For(density, width);

        Assert.Equal(barHeight, style.BarHeight);
        Assert.Equal(percentColumn, style.PercentColumnWidth);
    }

    [Theory]
    [InlineData(MetricDensity.Regular, 318)]
    [InlineData(MetricDensity.Compact, 204)]
    [InlineData(MetricDensity.Compact, 211)]
    public void WidestTimeAndPercentageNeverMeetInsideABar(MetricDensity density, double width) => WpfTestHost.Run(() =>
    {
        var style = GaugeStyle.For(density, width);
        var timer = GaugeText.Timer("23h 59m", GaugeText.TimerInk.Fit(style.BarHeight).Cap);
        var percent = GaugeText.Percent(100, GaugeText.PercentInk.Fit(style.BarHeight).Cap);

        Assert.True(style.BarHeight >= 20);
        Assert.True((0.48 * style.BarHeight) + timer.Width + percent.Width + 8 <= width);
    });

    [Theory]
    [InlineData(MetricDensity.Regular, 318)]
    [InlineData(MetricDensity.Compact, 204)]
    [InlineData(MetricDensity.Compact, 211)]
    public void HundredPercentFitsItsColumnAndTheLongestTimeFitsBesideTheDonut(
        MetricDensity density,
        double width) => WpfTestHost.Run(() =>
        {
            var style = GaugeStyle.For(density, width);
            var available = width - style.DonutMetaGap - style.DonutDiameter - 8 - style.PercentColumnWidth;

            Assert.True(GaugeText.Percent(100, style.PercentCap).Width <= style.PercentColumnWidth);
            Assert.True(GaugeText.Timer("3d 11h 19m", style.DonutTimerCap).Width <= available);
        });

    [Fact]
    public void BundledCountdownFontIsUsedAndItsDigitsShareOneWidth() => WpfTestHost.Run(() =>
    {
        var font = GaugeFont.Timer;
        var digits = "0123456789".Select(digit => font.Advance(font.Glyph(digit))).ToArray();

        Assert.True(font.IsBundled);
        Assert.Equal(0.7, font.CapRatio, precision: 3);
        Assert.Single(digits.Select(width => Math.Round(width, 4)).Distinct());
    });

    [Fact]
    public void BarTextFillsTheBarHeightWithoutBeingCut() => WpfTestHost.Run(() =>
    {
        const double Height = 36;
        foreach (var ink in new[] { GaugeText.TimerInk, GaugeText.PercentInk })
        {
            var (cap, raise) = ink.Fit(Height);
            var baseline = (Height / 2) - raise + (cap / 2);

            Assert.InRange(baseline - (ink.Top * cap), -0.01, 1);
            Assert.InRange(baseline - (ink.Bottom * cap), Height - 1, Height + 0.01);
        }
    });

    [Fact]
    public void EmojiAreSplitFromCommentsAndDrawnInColour() => WpfTestHost.Run(() =>
    {
        Assert.Equal(("Pacing well", "😊"), ColorEmoji.SplitTrailing("Pacing well 😊"));
        Assert.Equal(("Take it easy", "⚡"), ColorEmoji.SplitTrailing("Take it easy ⚡"));
        Assert.Equal(("Good pace", null), ColorEmoji.SplitTrailing("Good pace"));
        Assert.Equal((string.Empty, null), ColorEmoji.SplitTrailing(string.Empty));

        var picture = Assert.IsType<DrawingImage>(ColorEmoji.Picture("😊"));
        Assert.True(Assert.IsType<DrawingGroup>(picture.Drawing).Children.Count > 2);
        Assert.Null(ColorEmoji.Picture("A"));
    });
}

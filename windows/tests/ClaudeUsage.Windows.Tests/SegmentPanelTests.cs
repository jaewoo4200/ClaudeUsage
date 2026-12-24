using ClaudeUsage.Windows.Controls;

namespace ClaudeUsage.Windows.Tests;

public sealed class SegmentPanelTests
{
    [Theory]
    [InlineData(new double[] { 40, 60, 30, 35 }, 360, new double[] { 60, 60, 60, 60 })]
    [InlineData(new double[] { 30, 60, 58, 62 }, 230, new double[] { 50, 60, 58, 62 })]
    [InlineData(new double[] { 10, 90, 20, 30 }, 180, new double[] { 30, 90, 30, 30 })]
    [InlineData(new double[] { 60, 60, 60, 60 }, 120, new double[] { 30, 30, 30, 30 })]
    [InlineData(new double[0], 100, new double[0])]
    public void SegmentsAreEqualWhenTheyFitAndOtherwiseOnlyShortOnesGrow(
        double[] natural,
        double available,
        double[] expected)
    {
        Assert.Equal(expected, SegmentPanel.Widths(natural, available));
    }

    [Fact]
    public void UnlimitedSpaceKeepsEqualWidths()
    {
        Assert.Equal([60d, 60d], SegmentPanel.Widths([40, 60], double.PositiveInfinity));
    }
}

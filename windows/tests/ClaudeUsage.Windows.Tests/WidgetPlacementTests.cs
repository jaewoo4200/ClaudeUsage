using System.Drawing;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views.Widgets;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Tests;

public sealed class WidgetPlacementTests
{
    private static readonly WpfSize Card = new(240, 300);

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(2.0)]
    public void TheFirstCardStandsTwentyUnitsFromTheTopRightCorner(double scale)
    {
        var placement = new WidgetPlacement(new Rectangle(0, 0, 3840, 2100), scale);

        var window = placement.DefaultWindow(Card, WidgetWindowSlot.Only);

        // The window is 12 units larger than the card on every side.
        Assert.Equal(3840 - (8 * scale), window.Right);
        Assert.Equal(8 * scale, window.Top);
        Assert.Equal(264 * scale, window.Width);
        Assert.Equal(324 * scale, window.Height);
    }

    [Fact]
    public void FurtherCardsStandSixteenUnitsToTheLeft()
    {
        var placement = new WidgetPlacement(new Rectangle(0, 0, 1920, 1040), 1);

        var first = placement.DefaultWindow(Card, new WidgetWindowSlot(0, 3));
        var second = placement.DefaultWindow(Card, new WidgetWindowSlot(1, 3));
        var third = placement.DefaultWindow(Card, new WidgetWindowSlot(2, 3));

        Assert.Equal(first.Left - 256, second.Left);
        Assert.Equal(second.Left - 256, third.Left);
        Assert.Equal(first.Top, third.Top);
    }

    [Fact]
    public void NarrowMonitorsPutTheCardsBelowEachOther()
    {
        var placement = new WidgetPlacement(new Rectangle(0, 0, 500, 1040), 1);

        var first = placement.DefaultWindow(Card, new WidgetWindowSlot(0, 2));
        var second = placement.DefaultWindow(Card, new WidgetWindowSlot(1, 2));

        Assert.Equal(first.Left, second.Left);
        Assert.Equal(first.Top + 316, second.Top);
    }

    [Fact]
    public void ASmallCardStillGetsTheSmallestWindow()
    {
        Assert.Equal(new WpfSize(240, 180), WidgetPlacement.CardSize(new WpfSize(240, 120.2)));
        Assert.Equal(new WpfSize(481, 321), WidgetPlacement.CardSize(new WpfSize(480.2, 320.4)));
    }

    [Theory]
    [InlineData(double.NaN, 200)]
    [InlineData(240, double.NaN)]
    [InlineData(double.PositiveInfinity, 200)]
    [InlineData(0, 200)]
    [InlineData(240, 0)]
    public void ImpossibleSizesAreRefused(double width, double height) =>
        Assert.Null(WidgetPlacement.CardSize(new WpfSize(width, height)));

    [Fact]
    public void ClampKeepsTheCardTwentyUnitsInsideAndPrefersTheTopLeftCorner()
    {
        var placement = new WidgetPlacement(new Rectangle(100, 50, 800, 600), 1);

        Assert.Equal(
            new Rectangle(900 - 8 - 264, 650 - 8 - 324, 264, 324),
            placement.Clamp(new Rectangle(5000, 5000, 264, 324)));
        Assert.Equal(
            new Rectangle(108, 58, 264, 324),
            placement.Clamp(new Rectangle(-500, -500, 264, 324)));
        Assert.Equal(
            new Rectangle(108, 58, 900, 900),
            placement.Clamp(new Rectangle(300, 300, 900, 900)));
    }

    [Fact]
    public void ADroppedWidgetMayCrossTheEdgeButStaysReachable()
    {
        var placement = new WidgetPlacement(new Rectangle(0, 0, 1000, 800), 1);
        var acrossTheEdge = new Rectangle(-100, 700, 264, 324);

        Assert.Equal(acrossTheEdge, placement.KeepReachable(acrossTheEdge));
        Assert.Equal(
            new Rectangle(52 - 264, 800 - 52, 264, 324),
            placement.KeepReachable(new Rectangle(-900, 5000, 264, 324)));
    }

    [Fact]
    public void TheLimitLeavesTheMarginOnBothSides()
    {
        var placement = new WidgetPlacement(new Rectangle(0, 0, 1920, 1000), 2);

        Assert.Equal(new WpfSize(920, 460), placement.Limit);
    }
}

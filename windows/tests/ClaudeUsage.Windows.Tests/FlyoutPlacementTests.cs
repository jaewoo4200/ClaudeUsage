using System.Drawing;
using ClaudeUsage.Windows.Views.Flyout;
using Size = System.Windows.Size;

namespace ClaudeUsage.Windows.Tests;

public sealed class FlyoutPlacementTests
{
    private const int Taskbar = 48;
    private static readonly Rectangle Monitor = new(0, 0, 1920, 1080);
    private static readonly Size Window = new(360, 645);

    [Theory]
    [InlineData(TaskbarEdge.Bottom)]
    [InlineData(TaskbarEdge.Top)]
    [InlineData(TaskbarEdge.Left)]
    [InlineData(TaskbarEdge.Right)]
    public void TheWorkAreaTellsWhereTheTaskbarIs(TaskbarEdge edge) =>
        Assert.Equal(edge, FlyoutPlacement.ResolveEdge(Monitor, WithoutTaskbar(edge), reported: null));

    [Fact]
    public void AHiddenTaskbarIsFoundThroughTheShell()
    {
        Assert.Equal(TaskbarEdge.Left, FlyoutPlacement.ResolveEdge(Monitor, Monitor, TaskbarEdge.Left));
        Assert.Equal(TaskbarEdge.Bottom, FlyoutPlacement.ResolveEdge(Monitor, Monitor, reported: null));
        Assert.Equal(
            WithoutTaskbar(TaskbarEdge.Left),
            FlyoutPlacement.UsableArea(Monitor, Monitor, TaskbarEdge.Left, Taskbar));
        Assert.Equal(
            WithoutTaskbar(TaskbarEdge.Bottom),
            FlyoutPlacement.UsableArea(Monitor, WithoutTaskbar(TaskbarEdge.Bottom), TaskbarEdge.Bottom, Taskbar));
    }

    [Theory]
    [InlineData(TaskbarEdge.Bottom, 1700, 1060, 1364, 375)]
    [InlineData(TaskbarEdge.Top, 1700, 20, 1364, 60)]
    [InlineData(TaskbarEdge.Left, 20, 1000, 60, 379)]
    [InlineData(TaskbarEdge.Right, 1900, 1000, 1500, 379)]
    public void TheFlyoutOpensNextToTheClickedIcon(TaskbarEdge edge, int clickX, int clickY, int x, int y)
    {
        var spot = Spot(edge, new Point(clickX, clickY));

        Assert.Equal(new Point(x, y), FlyoutPlacement.Place(spot, Window));
    }

    [Theory]
    [InlineData(TaskbarEdge.Bottom, 1919, 1079)]
    [InlineData(TaskbarEdge.Bottom, 0, 1079)]
    [InlineData(TaskbarEdge.Top, 1919, 0)]
    [InlineData(TaskbarEdge.Left, 0, 0)]
    [InlineData(TaskbarEdge.Right, 1919, 1079)]
    public void TheWholeFlyoutStaysInsideTheWorkArea(TaskbarEdge edge, int clickX, int clickY)
    {
        foreach (var scale in new[] { 1, 1.25, 1.5 })
        {
            var spot = Spot(edge, new Point(clickX, clickY), scale);
            var size = new Size(360, FlyoutPlacement.ResolveHeight(spot, 645));

            var corner = FlyoutPlacement.Place(spot, size);

            var margin = (int)(FlyoutPlacement.Margin * scale);
            var allowed = Rectangle.Inflate(spot.Area, -margin, -margin);
            var window = new Rectangle(
                corner,
                new System.Drawing.Size((int)Math.Round(360 * scale), (int)Math.Round(size.Height * scale)));
            Assert.True(allowed.Contains(window), $"{window} is outside {allowed} at {scale}.");
        }
    }

    [Fact]
    public void WithoutAClickTheFlyoutOpensAtTheTrayCorner()
    {
        var spot = Spot(TaskbarEdge.Bottom, anchor: null);

        Assert.Equal(new Point(1920 - 360 - 12, 1032 - 645 - 12), FlyoutPlacement.Place(spot, Window));
    }

    [Fact]
    public void ThePointerCountsOnlyOnTheTaskbar()
    {
        var area = WithoutTaskbar(TaskbarEdge.Bottom);

        Assert.Equal(new Point(1700, 1060), FlyoutPlacement.ResolveAnchor(Monitor, area, new Point(1700, 1060)));
        Assert.Null(FlyoutPlacement.ResolveAnchor(Monitor, area, new Point(400, 300)));
        Assert.Null(FlyoutPlacement.ResolveAnchor(Monitor, area, new Point(2500, 1060)));
    }

    [Fact]
    public void AMonitorLeftOfTheMainOneUsesItsOwnCoordinates()
    {
        var spot = new FlyoutSpot(new Rectangle(-2560, 100, 2560, 1392), TaskbarEdge.Bottom, new Point(-100, 1510), 1.5);

        var corner = FlyoutPlacement.Place(spot, Window);

        Assert.Equal(new Point(-540 - 64, 1492 - 968 - 18), corner);
    }

    [Theory]
    [InlineData(1032, 1, 645)]
    [InlineData(600, 1, 576)]
    [InlineData(1032, 2, 492)]
    [InlineData(200, 1, 240)]
    public void TheHeightFollowsTheMonitor(int areaHeight, double scale, double expected)
    {
        var spot = new FlyoutSpot(new Rectangle(0, 0, 1920, areaHeight), TaskbarEdge.Bottom, null, scale);

        Assert.Equal(expected, FlyoutPlacement.ResolveHeight(spot, 645));
    }

    private static FlyoutSpot Spot(TaskbarEdge edge, Point? anchor, double scale = 1) =>
        new(WithoutTaskbar(edge), edge, anchor, scale);

    private static Rectangle WithoutTaskbar(TaskbarEdge edge) => edge switch
    {
        TaskbarEdge.Top => Rectangle.FromLTRB(0, Taskbar, Monitor.Right, Monitor.Bottom),
        TaskbarEdge.Left => Rectangle.FromLTRB(Taskbar, 0, Monitor.Right, Monitor.Bottom),
        TaskbarEdge.Right => Rectangle.FromLTRB(0, 0, Monitor.Right - Taskbar, Monitor.Bottom),
        _ => Rectangle.FromLTRB(0, 0, Monitor.Right, Monitor.Bottom - Taskbar),
    };
}

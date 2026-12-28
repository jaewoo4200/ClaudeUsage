using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views.Widgets;
using WpfPoint = System.Windows.Point;

namespace ClaudeUsage.Windows.Tests;

public sealed class WidgetInteractionTests
{
    [Fact]
    public void OnePressStartsOneDragAfterThreeUnits()
    {
        var interaction = new WidgetInteraction();

        interaction.Press(new WpfPoint(10, 10), canDrag: true);

        Assert.False(interaction.TryStartDrag(new WpfPoint(12, 10)));
        Assert.False(interaction.IsDragging);
        Assert.True(interaction.TryStartDrag(new WpfPoint(13, 10)));
        Assert.True(interaction.IsDragging);
        Assert.False(interaction.TryStartDrag(new WpfPoint(60, 60)));
        Assert.True(interaction.Finish());
    }

    [Fact]
    public void NothingIsDraggedWithoutAPress()
    {
        var interaction = new WidgetInteraction();

        Assert.False(interaction.TryStartDrag(new WpfPoint(50, 50)));
        Assert.False(interaction.IsActive);
    }

    [Fact]
    public void APressOnAButtonHoldsTheWidgetButNeverMovesIt()
    {
        var interaction = new WidgetInteraction();

        interaction.Press(new WpfPoint(10, 10), canDrag: false);

        Assert.True(interaction.IsActive);
        Assert.False(interaction.TryStartDrag(new WpfPoint(90, 90)));
        Assert.False(interaction.Finish());
    }

    [Fact]
    public void FinishingTwiceIsReportedOnce()
    {
        var interaction = new WidgetInteraction();
        List<bool> reported = [];
        interaction.Finished += (_, _) => reported.Add(interaction.IsActive);
        interaction.Press(new WpfPoint(10, 10), canDrag: true);

        interaction.Finish();
        interaction.Finish();

        Assert.Equal([false], reported);
    }

    [Fact]
    public void HoveringOpensTheMixUntilThePointerLeavesTheWidget()
    {
        using var mix = new WidgetBreakdownPresentation(new AppSettings());

        mix.Reveal();
        Assert.True(mix.IsOpen);
        mix.DismissAfterExit();

        Assert.False(mix.IsOpen);
        mix.Reveal();
        Assert.True(mix.IsOpen);
    }

    [Fact]
    public void AClosedMixIgnoresHoveringUntilThePointerLeft()
    {
        using var mix = new WidgetBreakdownPresentation(new AppSettings());
        mix.Reveal();

        mix.Toggle();
        mix.Reveal();
        Assert.False(mix.IsOpen);

        mix.DismissAfterExit();
        mix.Reveal();
        Assert.True(mix.IsOpen);
    }

    [Fact]
    public void ThePinKeepsTheMixOpenAndTheTitleRemovesThePin()
    {
        var settings = new AppSettings();
        using var mix = new WidgetBreakdownPresentation(settings);

        mix.TogglePin();
        mix.DismissAfterExit();
        Assert.True(settings.WidgetBreakdownPinned);
        Assert.True(mix.IsOpen);

        mix.Toggle();
        Assert.False(settings.WidgetBreakdownPinned);
        Assert.False(mix.IsOpen);

        mix.Toggle();
        Assert.True(mix.IsOpen);
        Assert.False(settings.WidgetBreakdownPinned);
    }

    [Fact]
    public void AnotherLayoutClosesOnlyAMixThatIsNotPinned()
    {
        var settings = new AppSettings();
        using var mix = new WidgetBreakdownPresentation(settings);
        mix.Show();

        mix.ResetForLayoutChange();
        Assert.False(mix.IsOpen);

        settings.WidgetBreakdownPinned = true;
        mix.ResetForLayoutChange();
        Assert.True(mix.IsOpen);
    }
}

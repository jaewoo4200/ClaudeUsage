using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Flyout;

namespace ClaudeUsage.Windows.Tests;

public sealed class FlyoutFooterTests
{
    private const string SignOut = "flyout-sign-out-button";

    [Theory]
    [InlineData(AppLanguage.English)]
    [InlineData(AppLanguage.Korean)]
    public void TheButtonsHaveTheMacOrderAndNames(AppLanguage language) => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost(new AppSettings { Language = language }).Show();
        var expected = new[]
        {
            "show_widget", "today_tokens_details", "open_usage_history", "settings_title", "retry", "claude_logout", "quit",
        };

        var buttons = Buttons(host);

        Assert.Equal(expected.Select(key => L10n.T(key, language)), buttons.Select(AutomationProperties.GetName));
        Assert.All(buttons.Skip(1), button => Assert.Equal(AutomationProperties.GetName(button), button.ToolTip));
        Assert.IsType<TodayTokensButton>(buttons[1]);
    });

    [Fact]
    public void EveryButtonOnlyAsksTheAppToAct() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();

        foreach (var button in Buttons(host).Where(button => button is not TodayTokensButton))
        {
            host.Click(button);
        }

        Assert.Equal(
            [
                nameof(IAppActions.ToggleWidgets),
                nameof(IAppActions.OpenHistory),
                nameof(IAppActions.OpenSettings),
                nameof(IAppActions.Refresh),
                nameof(IAppActions.DisconnectClaude),
                nameof(IAppActions.Quit),
            ],
            host.Calls);
        Assert.True(host.Window.IsVisible);
    });

    [Fact]
    public void OnlyASignedInClaudeCanBeSignedOut() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();
        Assert.NotNull(host.Find<Button>(SignOut));

        host.Store.Claude = ProviderState<ClaudeAccountSnapshot>.NeedsLogin;
        host.Settle();

        Assert.Null(host.Find<Button>(SignOut));
    });

    [Fact]
    public void TheWidgetButtonFollowsTheSetting() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();
        var button = Buttons(host)[0];
        var glyph = Assert.Single(WpfTestHost.Descendants<FlyoutGlyph>(button));
        Assert.Equal(FlyoutGlyphKind.ShowWidget, glyph.Kind);

        host.Settings.FloatingWidgetVisible = true;

        Assert.Equal("Hide widget", AutomationProperties.GetName(button));
        Assert.Equal("Hide widget", Assert.Single(WpfTestHost.Descendants<TextBlock>(button)).Text);
        Assert.Equal(FlyoutGlyphKind.HideWidget, glyph.Kind);
    });

    [Fact]
    public void ButtonsAreEasyToHitWithoutChangingTheRow() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();
        var footer = Assert.Single(WpfTestHost.Descendants<FlyoutFooter>(host.Window));

        Assert.Equal(16, footer.ActualHeight);
        Assert.All(Buttons(host), button =>
        {
            Assert.InRange(button.ActualHeight, 24, 28);
            Assert.True(button.ActualWidth >= 28);
            Assert.True(button.Focusable && button.IsTabStop);
        });
    });

    [Fact]
    public void AClosedFooterStopsListening() => WpfTestHost.Run(() =>
    {
        using var fixture = new SurfaceFixture();
        var footer = new FlyoutFooter(fixture.Context);

        footer.Dispose();
        fixture.Store.IsRefreshing = true;

        Assert.False(footer.IsRefreshing);
    });

    [Fact]
    public void TheRefreshMarkTurnsOnlyWhileRefreshingInView() => WpfTestHost.Run(() =>
    {
        var animationsEnabled = true;
        var motion = new SystemMotionSettings(() => animationsEnabled, Dispatcher.CurrentDispatcher);
        var mark = new RefreshMark(motion);
        using var host = new WpfTestHost(new AppSettings(), mark);
        mark.IsRefreshing = true;
        Assert.False(mark.IsTurning);

        host.Show();
        Assert.True(mark.IsTurning);

        animationsEnabled = false;
        motion.ProcessSystemParametersChange(nameof(SystemParameters.ClientAreaAnimation));
        Assert.False(mark.IsTurning);

        animationsEnabled = true;
        motion.ProcessSystemParametersChange(nameof(SystemParameters.ClientAreaAnimation));
        Assert.True(mark.IsTurning);

        mark.IsRefreshing = false;
        Assert.False(mark.IsTurning);
        Assert.Equal(0, ((System.Windows.Media.RotateTransform)mark.RenderTransform).Angle);

        mark.IsRefreshing = true;
        host.Hide();
        Assert.False(mark.IsTurning);
    });

    [Fact]
    public void TheFooterShowsThatUsageIsBeingRead() => WpfTestHost.Run(() =>
    {
        using var host = new FlyoutTestHost().Show();
        var footer = Assert.Single(WpfTestHost.Descendants<FlyoutFooter>(host.Window));

        host.Store.IsRefreshing = true;
        Assert.True(footer.IsRefreshing);

        host.Store.IsRefreshing = false;
        Assert.False(footer.IsRefreshing);
    });

    private static ButtonBase[] Buttons(FlyoutTestHost host) =>
        [.. WpfTestHost.Descendants<ButtonBase>(WpfTestHost.Descendants<FlyoutFooter>(host.Window).Single())
            .Where(button => button.IsVisible)];
}

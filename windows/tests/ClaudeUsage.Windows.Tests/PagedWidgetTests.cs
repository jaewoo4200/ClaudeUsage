using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Widgets;

namespace ClaudeUsage.Windows.Tests;

public sealed class PagedWidgetTests
{
    [Fact]
    public void ArrowsGoRoundThroughTheVisibleServices() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex, UsageProvider.Gemini);
        List<UsageProvider> pages = [Page(fixture)];

        foreach (var button in new[] { "widget-next", "widget-next", "widget-next", "widget-previous" })
        {
            fixture.Click(button);
            pages.Add(Page(fixture));
        }

        Assert.Equal(
            [UsageProvider.Claude, UsageProvider.Codex, UsageProvider.Gemini, UsageProvider.Claude, UsageProvider.Gemini],
            pages);
        Assert.Equal(L10n.T("widget_previous_provider", AppLanguage.English), fixture.FindById("widget-previous")?.ToolTip);
        Assert.Equal(L10n.T("widget_next_provider", AppLanguage.English), fixture.FindById("widget-next")?.ToolTip);
    });

    [Fact]
    public void DotsShowThePageInTheAccentColour() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex);
        fixture.Click("widget-next");

        var dots = fixture.Find<Ellipse>().Where(dot => dot is { IsVisible: true, ActualWidth: 6 }).ToArray();

        Assert.Equal(2, dots.Length);
        Assert.Equal(Color(fixture, "AccentMutedBrush"), ((SolidColorBrush)dots[0].Fill).Color);
        Assert.Equal(Color(fixture, "AccentBrush"), ((SolidColorBrush)dots[1].Fill).Color);
    });

    [Fact]
    public void KeysChangeThePage() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex, UsageProvider.Gemini);

        Assert.True(fixture.View.HandlePageKey(Key.End));
        Assert.Equal(UsageProvider.Gemini, Page(fixture));
        Assert.True(fixture.View.HandlePageKey(Key.Left));
        Assert.Equal(UsageProvider.Codex, Page(fixture));
        Assert.True(fixture.View.HandlePageKey(Key.Home));
        Assert.Equal(UsageProvider.Claude, Page(fixture));
        Assert.True(fixture.View.HandlePageKey(Key.Right));
        Assert.Equal(UsageProvider.Codex, Page(fixture));
        Assert.False(fixture.View.HandlePageKey(Key.Up));

        fixture.Settings.WidgetLayout = WidgetLayoutMode.Stacked;
        Assert.False(fixture.View.HandlePageKey(Key.Left));
    });

    [Fact]
    public void AHiddenServiceGivesItsPageToTheFirstVisibleOne() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex, UsageProvider.Gemini);
        fixture.Click("widget-next");

        fixture.Settings.GeminiVisible = false;
        fixture.Host.Settle();
        Assert.Equal(UsageProvider.Codex, Page(fixture));

        fixture.Settings.GeminiVisible = true;
        fixture.Settings.CodexVisible = false;
        fixture.Host.Settle();
        Assert.Equal(UsageProvider.Claude, Page(fixture));
    });

    [Fact]
    public void AServiceThatComesBackGetsItsPageBack() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex, UsageProvider.Gemini);
        Assert.True(fixture.View.HandlePageKey(Key.End));

        fixture.Settings.GeminiVisible = false;
        fixture.Settings.CompanionEnabled = !fixture.Settings.CompanionEnabled;
        fixture.Host.Settle();
        Assert.Equal(UsageProvider.Claude, Page(fixture));

        fixture.Settings.GeminiVisible = true;
        fixture.Host.Settle();
        Assert.Equal(UsageProvider.Gemini, Page(fixture));
    });

    [Fact]
    public void AStandInPageIsNotTheChosenOneUntilTheUserGoesOn() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex, UsageProvider.Gemini);

        // Nobody chose Codex, so Claude takes its page back.
        fixture.Settings.ClaudeVisible = false;
        fixture.Host.Settle();
        Assert.Equal(UsageProvider.Codex, Page(fixture));
        fixture.Settings.ClaudeVisible = true;
        fixture.Host.Settle();
        Assert.Equal(UsageProvider.Claude, Page(fixture));

        fixture.Settings.ClaudeVisible = false;
        fixture.Host.Settle();
        fixture.Click("widget-next");
        fixture.Settings.ClaudeVisible = true;
        fixture.Host.Settle();
        Assert.Equal(UsageProvider.Gemini, Page(fixture));
    });

    [Fact]
    public void AWidgetWithoutPagesForgetsThePage() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex);
        fixture.Click("widget-next");

        fixture.Settings.CodexVisible = false;
        fixture.Host.Settle();
        Assert.IsNotType<PagedWidgetLayout>(fixture.Layout);
        fixture.Settings.CodexVisible = true;
        fixture.Host.Settle();

        Assert.Equal(UsageProvider.Claude, Page(fixture));
    });

    [Fact]
    public void AnotherLayoutForgetsThePage() => WpfTestHost.Run(() =>
    {
        using var fixture = Create(UsageProvider.Claude, UsageProvider.Codex);
        fixture.Click("widget-next");

        fixture.Settings.WidgetLayout = WidgetLayoutMode.Stacked;
        fixture.Settings.WidgetLayout = WidgetLayoutMode.Paged;

        Assert.Equal(UsageProvider.Claude, Page(fixture));
    });

    [Fact]
    public void APageSlidesAndFadesInFromTheRightAndTheOldOneIsReleased() => WpfTestHost.Run(() =>
    {
        var stage = new Stage(areAnimationsEnabled: () => true);
        using var host = stage.Show();

        stage.Pages.Show(stage.CreatePage(UsageProvider.Codex), animate: true);

        Assert.True(stage.Pages.IsMoving);
        var sections = stage.Pages.Sections.ToArray();
        Assert.Equal([UsageProvider.Codex, UsageProvider.Claude], sections.Select(section => section.Provider));
        Assert.Equal(0, sections[0].Opacity);
        Assert.Equal(stage.Pages.ActualWidth, ((TranslateTransform)sections[0].RenderTransform).X);
        Assert.Equal(TimeSpan.FromMilliseconds(180), WidgetPageHost.TransitionDuration);

        WaitUntil(() => !stage.Pages.IsMoving);
        AssertInPlace(stage, UsageProvider.Codex);
        Assert.False(sections[1].IsVisible);
        Assert.Null(sections[1].Rows);
    });

    [Fact]
    public void OnlyTheNewPageCountsForTheHeight() => WpfTestHost.Run(() =>
    {
        var stage = new Stage(areAnimationsEnabled: () => true);
        using var host = stage.Show();
        var claude = stage.Pages.ActualHeight;

        stage.Pages.Show(stage.CreatePage(UsageProvider.Codex), animate: true);
        host.Window.UpdateLayout();

        Assert.True(stage.Pages.IsMoving);
        Assert.True(stage.Pages.ActualHeight < claude - 40);
    });

    [Fact]
    public void ReducedMotionOfTheSystemOrTheAppChangesThePageAtOnce() => WpfTestHost.Run(() =>
    {
        var still = new Stage(areAnimationsEnabled: () => false);
        using (still.Show())
        {
            still.Pages.Show(still.CreatePage(UsageProvider.Codex), animate: true);
            AssertInPlace(still, UsageProvider.Codex);
        }

        var reduced = new Stage(areAnimationsEnabled: () => true);
        using (reduced.Show())
        {
            reduced.Settings.ReducedMotion = true;
            reduced.Pages.Show(reduced.CreatePage(UsageProvider.Codex), animate: true);
            AssertInPlace(reduced, UsageProvider.Codex);
        }
    });

    [Fact]
    public void SwitchingSystemAnimationsOffEndsARunningTransition() => WpfTestHost.Run(() =>
    {
        var areEnabled = true;
        var stage = new Stage(() => areEnabled);
        using var host = stage.Show();
        stage.Pages.Show(stage.CreatePage(UsageProvider.Codex), animate: true);
        Assert.True(stage.Pages.IsMoving);

        areEnabled = false;
        stage.Motion.ProcessSystemParametersChange(nameof(SystemParameters.ClientAreaAnimation));
        host.Window.UpdateLayout();

        AssertInPlace(stage, UsageProvider.Codex);
    });

    [Fact]
    public void AFastSecondClickReplacesTheRunningTransition() => WpfTestHost.Run(() =>
    {
        var stage = new Stage(areAnimationsEnabled: () => true);
        using var host = stage.Show();

        stage.Pages.Show(stage.CreatePage(UsageProvider.Codex), animate: true);
        stage.Pages.Show(stage.CreatePage(UsageProvider.Claude), animate: true);

        Assert.Equal(
            [UsageProvider.Claude, UsageProvider.Codex],
            stage.Pages.Sections.Select(section => section.Provider));
        WaitUntil(() => !stage.Pages.IsMoving);
        AssertInPlace(stage, UsageProvider.Claude);
    });

    private static void AssertInPlace(Stage stage, UsageProvider provider)
    {
        var section = Assert.Single(stage.Pages.Sections);
        Assert.Equal(provider, section.Provider);
        Assert.Equal(1, section.Opacity);
        Assert.True(section.RenderTransform.Value.IsIdentity);
        Assert.Single(WpfTestHost.Descendants<ProviderWidgetSection>(stage.Pages));
    }

    private static WidgetViewFixture Create(params UsageProvider[] providers)
    {
        var settings = WidgetViewFixture.CreateSettings(WidgetLayoutMode.Paged, providers: providers);
        settings.ReducedMotion = true;
        return new WidgetViewFixture(settings);
    }

    private static UsageProvider Page(WidgetViewFixture fixture)
    {
        var section = Assert.Single(fixture.Sections);
        Assert.Equal(((PagedWidgetLayout)fixture.Layout).Page, section.Provider);
        Assert.NotNull(fixture.FindById($"widget-page-{WidgetPositionKeys.For(section.Provider)}"));
        return section.Provider;
    }

    private static Color Color(WidgetViewFixture fixture, string brush) =>
        ((SolidColorBrush)fixture.View.FindResource(brush)).Color;

    private static void WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(15);
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
        }

        Assert.True(condition(), "The transition did not end in time.");
    }

    /// <summary>The pages alone, with system animations that the test controls.</summary>
    private sealed class Stage
    {
        private readonly SurfaceFixture _surface = new(WidgetViewFixture.CreateSettings());
        private readonly WidgetScope _scope;

        public Stage(Func<bool> areAnimationsEnabled)
        {
            Motion = new SystemMotionSettings(areAnimationsEnabled, Dispatcher.CurrentDispatcher);
            Pages = new WidgetPageHost(Settings, Motion) { Width = 204 };
            _scope = new WidgetScope(
                _surface.Context,
                new WidgetBreakdownPresentation(Settings),
                new WidgetInteraction(),
                static () => { });
        }

        public AppSettings Settings => _surface.Settings;

        public SystemMotionSettings Motion { get; }

        public WidgetPageHost Pages { get; }

        public ProviderWidgetSection CreatePage(UsageProvider provider) => new(_scope, provider);

        public WpfTestHost Show()
        {
            Pages.Show(CreatePage(UsageProvider.Claude), animate: false);
            var host = new WpfTestHost(Settings, Pages);
            host.Show();
            return host;
        }
    }
}

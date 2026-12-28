using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using ClaudeUsage.Windows.Views.Widgets;
using Forms = System.Windows.Forms;

namespace ClaudeUsage.Windows.Tests;

public sealed class WidgetWindowHostTests
{
    private const WidgetPanelKind Combined = WidgetPanelKind.Combined;
    private const WidgetPanelKind Claude = WidgetPanelKind.Claude;
    private const WidgetPanelKind Codex = WidgetPanelKind.Codex;
    private const WidgetPanelKind Gemini = WidgetPanelKind.Gemini;

    [Fact]
    public void WindowsFollowTheVisibilitySetting() => Run(WidgetLayoutMode.Stacked, stage =>
    {
        stage.Settings.FloatingWidgetVisible = false;
        stage.Host.Start();
        Assert.Empty(stage.Shown);

        stage.Settings.FloatingWidgetVisible = true;
        Assert.Equal([Combined], stage.Shown);

        stage.Settings.FloatingWidgetVisible = false;
        Assert.Empty(stage.Shown);
    });

    [Fact]
    public void ShowingWidgetsNeverActivatesThem() => Run(WidgetLayoutMode.Separate, stage =>
    {
        stage.Host.Start();

        Assert.All(stage.Host.VisibleWindows, window => Assert.False(window.IsActive));
    });

    [Fact]
    public void AHiddenWindowStaysAwayUntilWidgetsAreShownAgain() => Run(WidgetLayoutMode.Separate, stage =>
    {
        stage.Settings.GeminiVisible = true;
        stage.Host.Start();
        Assert.Equal([Claude, Codex, Gemini], stage.Shown);

        stage.Host.Hide(Codex);
        Assert.Equal([Claude, Gemini], stage.Shown);
        Assert.True(stage.Settings.FloatingWidgetVisible);
        Assert.True(stage.Settings.CodexVisible);
        Assert.True(stage.Settings.SeparateCodexWidgetEnabled);

        stage.Host.Hide(Claude);
        stage.Host.Hide(Gemini);
        Assert.Empty(stage.Shown);
        Assert.False(stage.Settings.FloatingWidgetVisible);

        stage.Settings.FloatingWidgetVisible = true;
        Assert.Equal([Claude, Codex, Gemini], stage.Shown);
    });

    [Fact]
    public void AnotherLayoutDoesNotBringBackAHiddenWindow() => Run(WidgetLayoutMode.Separate, stage =>
    {
        stage.Host.Start();
        stage.Host.Hide(Claude);

        stage.Settings.WidgetLayout = WidgetLayoutMode.Paged;
        Assert.Equal([Combined], stage.Shown);

        stage.Settings.WidgetLayout = WidgetLayoutMode.Separate;
        Assert.Equal([Codex], stage.Shown);
    });

    [Fact]
    public void WindowsFollowTheLayoutTheServicesAndTheirSwitches() => Run(WidgetLayoutMode.Stacked, stage =>
    {
        stage.Host.Start();
        var combined = stage.Host.VisibleWindows.Single();

        stage.Settings.WidgetLayout = WidgetLayoutMode.Horizontal;
        Assert.Same(combined, stage.Host.VisibleWindows.Single());

        stage.Settings.WidgetLayout = WidgetLayoutMode.Separate;
        Assert.Equal([Claude, Codex], stage.Shown);

        stage.Settings.GeminiVisible = true;
        Assert.Equal([Claude, Codex, Gemini], stage.Shown);

        stage.Settings.SeparateClaudeWidgetEnabled = false;
        Assert.Equal([Codex, Gemini], stage.Shown);

        stage.Settings.CodexVisible = false;
        stage.Settings.ClaudeVisible = false;
        Assert.Equal([Combined], stage.Shown);
    });

    [Fact]
    public void AnObsoleteWindowIsClosedAndItsContentReleased() => Run(WidgetLayoutMode.Separate, stage =>
    {
        stage.Host.Start();
        var claude = stage.Host.VisibleWindows[0];
        var section = WpfTestHost.Descendants<ProviderWidgetSection>(claude).First();

        stage.Host.Hide(Claude);

        Assert.False(claude.IsVisible);
        Assert.Equal(0, new WindowInteropHelper(claude).Handle);
        Assert.Null(section.Rows);
        Assert.True(stage.Settings.WidgetPositions.ContainsKey(WidgetPositionKeys.Claude));
    });

    [Fact]
    public void ClosedWindowsLeaveNoListenersBehind() => Run(WidgetLayoutMode.Stacked, stage =>
    {
        stage.Host.Start();
        _ = stage.Shown;
        var combined = stage.Listeners;

        stage.Settings.WidgetLayout = WidgetLayoutMode.Separate;
        _ = stage.Shown;
        var separate = stage.Listeners;
        for (var round = 0; round < 3; round++)
        {
            stage.Settings.GeminiVisible = true;
            Assert.Equal([Claude, Codex, Gemini], stage.Shown);
            stage.Settings.GeminiVisible = false;
            Assert.Equal([Claude, Codex], stage.Shown);
            Assert.Equal(separate, stage.Listeners);

            stage.Settings.WidgetLayout = WidgetLayoutMode.Stacked;
            Assert.Equal([Combined], stage.Shown);
            Assert.Equal(combined, stage.Listeners);
            stage.Settings.WidgetLayout = WidgetLayoutMode.Separate;
        }

        stage.Host.CloseForExit();
        Assert.Equal(stage.ListenersWithoutHost, stage.Listeners);
    });

    [Fact]
    public void NewWindowsStandBesideEachOtherWithoutAGapForMissingOnes() => Run(WidgetLayoutMode.Separate, stage =>
    {
        stage.Settings.GeminiVisible = true;
        stage.Settings.SeparateCodexWidgetEnabled = false;
        stage.Host.Start();

        var places = stage.Host.VisibleWindows
            .Select(window => WidgetWindowNative.BoundsOf(new WindowInteropHelper(window).Handle)!.Value)
            .ToArray();

        var scale = System.Windows.Media.VisualTreeHelper.GetDpi(stage.Host.VisibleWindows[0]).DpiScaleX;
        if (Forms.Screen.FromRectangle(places[0]).WorkingArea.Width > 600 * scale)
        {
            Assert.Equal((int)Math.Ceiling(256 * scale), places[0].Left - places[1].Left, tolerance: 1);
            Assert.Equal(places[0].Top, places[1].Top);
        }
        else
        {
            Assert.True(places[1].Top > places[0].Top);
        }
    });

    [Fact]
    public void LeavingTheAppClosesTheWindowsAndKeepsTheSetting() => Run(WidgetLayoutMode.Separate, stage =>
    {
        stage.Host.Start();

        stage.Host.CloseForExit();
        stage.Settings.WidgetLayout = WidgetLayoutMode.Stacked;

        Assert.Empty(stage.Host.VisibleWindows);
        Assert.True(stage.Settings.FloatingWidgetVisible);
        Assert.Equal(
            [WidgetPositionKeys.Claude, WidgetPositionKeys.Codex],
            stage.Settings.WidgetPositions.Keys.Order());
    });

    [Fact]
    public void DiagnosticWindowsIgnoreTheSettingAndChangeNothing() => Run(
        WidgetLayoutMode.Separate,
        stage =>
        {
            stage.Settings.FloatingWidgetVisible = false;
            stage.Host.Start();
            Assert.Equal([Claude, Codex], stage.Shown);

            stage.Host.CloseForExit();

            Assert.False(stage.Settings.FloatingWidgetVisible);
            Assert.Empty(stage.Settings.WidgetPositions);
        },
        WidgetWindowMode.Diagnostic);

    private static void Run(
        WidgetLayoutMode layout,
        Action<Stage> test,
        WidgetWindowMode mode = WidgetWindowMode.Normal) => WpfTestHost.Run(() =>
        {
            using var stage = new Stage(layout, mode);
            test(stage);
        });

    /// <summary>A host whose windows are fully transparent.</summary>
    private sealed class Stage : IDisposable
    {
        private readonly SurfaceFixture _surface;

        public Stage(WidgetLayoutMode layout, WidgetWindowMode mode)
        {
            var settings = WidgetViewFixture.CreateSettings(layout);
            settings.FloatingWidgetVisible = true;
            _surface = new SurfaceFixture(settings);
            ListenersWithoutHost = Listeners;
            Host = new WidgetWindowHost(_surface.Context, mode);
            Host.WindowCreated += (_, window) =>
            {
                window.Opacity = 0;
                ThemeResourceManager.ApplyResources(window.Resources, settings, highContrast: false);
            };
        }

        public WidgetWindowHost Host { get; }

        public AppSettings Settings => _surface.Settings;

        /// <summary>How many parts follow the readings and the settings.</summary>
        public (int Readings, int Settings) Listeners => (
            Count(_surface.Store, nameof(UsageStore.Changed)),
            Count(_surface.Settings, nameof(AppSettings.PropertyChanged)));

        public (int Readings, int Settings) ListenersWithoutHost { get; }

        public IEnumerable<WidgetPanelKind> Shown
        {
            get
            {
                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
                return Host.VisibleWindows.Select(window => window.PanelKind);
            }
        }

        public void Dispose()
        {
            Host.CloseForExit();
            _surface.Dispose();
        }

        /// <summary>
        /// The compiler keeps the listeners of an event in a private field of its name. A weak event
        /// manager is one listener for many parts and does not keep them alive, so it does not count.
        /// </summary>
        private static int Count(object source, string eventName)
        {
            var field = source.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            return ((Delegate?)field.GetValue(source))?.GetInvocationList()
                .Count(listener => listener.Target is not WeakEventManager) ?? 0;
        }
    }
}

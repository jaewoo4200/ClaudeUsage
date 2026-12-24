using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Tests;

public sealed class GeminiStatusViewTests
{
    private readonly FakeGeminiConnection _connection = new();
    private readonly RecordingActions _actions = new();

    public static TheoryData<AppLanguage, AppearanceMode> Looks() => new()
    {
        { AppLanguage.Korean, AppearanceMode.Light },
        { AppLanguage.Korean, AppearanceMode.Dark },
        { AppLanguage.English, AppearanceMode.Light },
        { AppLanguage.English, AppearanceMode.Dark },
    };

    [Theory]
    [InlineData(AppLanguage.Korean)]
    [InlineData(AppLanguage.English)]
    public void EachStateHasItsOwnLinesAndOnlyOffersToConnectWhenThatHelps(AppLanguage language)
    {
        var store = Store(language);
        var updated = store.GeminiUpdatedText;
        Assert.NotNull(updated);
        Assert.Equal(GeminiStatusContent.Empty, ContentOf(store, Loaded()));
        Assert.Equal(new GeminiStatusContent(IsBusy: true), ContentOf(store, ProviderState<GeminiUsageData>.Loading));
        Assert.Equal(
            new GeminiStatusContent(
                Glyph: ConnectionGlyphKind.Sync,
                Headline: L10n.T("gemini_reconnecting", language),
                Updated: updated),
            ContentOf(store, Reconnecting()));

        var stale = ContentOf(store, Stale(isLoginRequired: false));
        var message = L10n.T("gemini_network_error", language);
        Assert.Equal((ConnectionGlyphKind.ClockAlert, L10n.T("gemini_stale", language)), (stale.Glyph!.Value, stale.Headline));
        Assert.Equal((message, message, updated), (stale.HeadlineHelp, stale.Detail, stale.Updated));
        Assert.False(stale.CanConnect);
        Assert.True(ContentOf(store, Stale(isLoginRequired: true)).CanConnect);

        Assert.Equal(new GeminiStatusContent(Error: message, CanConnect: true), ContentOf(store, Failed()));
        Assert.Equal(
            new GeminiStatusContent(CanConnect: true),
            ContentOf(store, ProviderState<GeminiUsageData>.NeedsLogin));
    }

    [Theory]
    [InlineData(AppLanguage.Korean)]
    [InlineData(AppLanguage.English)]
    public void TheTooltipTellsACachedReadingFromAMissingOne(AppLanguage language) => ConnectUiThread.Run(() =>
    {
        var store = Store(language);
        var button = new GeminiWidgetStatusButton(Context(store));

        store.Gemini = Reconnecting();
        Assert.Contains(L10n.T("gemini_reconnecting", language), Tooltip(button), StringComparison.Ordinal);
        Assert.Contains(store.GeminiUpdatedText!, Tooltip(button), StringComparison.Ordinal);

        store.Gemini = Stale(isLoginRequired: false);
        Assert.Contains(L10n.T("gemini_stale", language), Tooltip(button), StringComparison.Ordinal);

        store.GeminiUpdatedAt = null;
        store.Gemini = Failed();
        Assert.Contains(L10n.T("load_failed", language), Tooltip(button), StringComparison.Ordinal);
        Assert.DoesNotContain(L10n.T("gemini_stale", language), Tooltip(button), StringComparison.Ordinal);
        Assert.Null(store.GeminiUpdatedText);
        Assert.Equal(Tooltip(button), AutomationProperties.GetHelpText(button));
        Assert.Equal(L10n.T("gemini_connection_status", language), AutomationProperties.GetName(button));
    });

    [Fact]
    public void TheButtonKeepsItsSizeInEveryState() => ConnectUiThread.Run(() =>
    {
        var store = Store(AppLanguage.English);
        var button = new GeminiWidgetStatusButton(Context(store));
        var host = ConnectRendering.Host(button, store.Settings);
        var expected = new Dictionary<ProviderState<GeminiUsageData>, ConnectionGlyphKind>
        {
            [Loaded()] = ConnectionGlyphKind.Dot,
            [ProviderState<GeminiUsageData>.Loading] = ConnectionGlyphKind.Sync,
            [Reconnecting()] = ConnectionGlyphKind.Sync,
            [Stale(isLoginRequired: false)] = ConnectionGlyphKind.Alert,
            [Failed()] = ConnectionGlyphKind.Alert,
            [ProviderState<GeminiUsageData>.NeedsLogin] = ConnectionGlyphKind.Link,
        };

        foreach (var (state, glyph) in expected)
        {
            store.Gemini = state;
            ConnectRendering.Layout(host);

            Assert.Equal(glyph, button.Glyph);
            Assert.Equal(new System.Windows.Size(16, 16), host.DesiredSize);
            Assert.True(ConnectRendering.Render(host, $"button-{state.Status}") > 20, $"{state.Status} draws nothing.");
        }
    });

    [Theory]
    [MemberData(nameof(Looks))]
    public void EveryViewFitsInEveryState(AppLanguage language, AppearanceMode appearance) => ConnectUiThread.Run(() =>
    {
        var store = Store(language, appearance);
        _connection.RecoveryAttemptSummary = L10n.Format(
            "gemini_recovery_attempt", language, "14:05", "Firefox Profile 2", L10n.T("gemini_recovery_readFailed", language));
        _connection.RefreshFailureSummary = L10n.T("gemini_response_changed", language);
        var states = new[]
        {
            Loaded(), ProviderState<GeminiUsageData>.Loading, Reconnecting(), Stale(isLoginRequired: true),
            Failed(), ProviderState<GeminiUsageData>.NeedsLogin,
        };
        foreach (var state in states)
        {
            store.Gemini = state;
            var details = ConnectRendering.Host(new GeminiConnectionDetails(Context(store)), store.Settings);
            Assert.Equal(280, details.DesiredSize.Width);
            Assert.InRange(details.DesiredSize.Height, 60, 319);
            ConnectRendering.Render(details, $"details-{language}-{appearance}-{state.Status}");

            foreach (var (isCompact, width) in new[] { (false, 324d), (true, 208d) })
            {
                var status = new GeminiConnectionStatus(Context(store), isCompact);
                var host = ConnectRendering.Host(status, store.Settings);
                host.Background = (System.Windows.Media.Brush)host.Resources["SurfaceBrush"];
                ConnectRendering.Layout(host, width);
                Assert.True(host.DesiredSize.Width <= width);
                Assert.Equal(state.IsLoaded, host.DesiredSize.Height == 0);
                if (!state.IsLoaded)
                {
                    ConnectRendering.Render(host, $"status-{language}-{appearance}-{state.Status}-{(isCompact ? "compact" : "regular")}");
                }
            }
        }

        store.Gemini = Loaded();
        RenderRow(store, "loaded");
        store.Gemini = ProviderState<GeminiUsageData>.NeedsLogin;
        RenderRow(store, "disconnected");
    });

    [Fact]
    public void TheConnectButtonsOpenTheConnectionWindow() => ConnectUiThread.Run(() =>
    {
        var store = Store(AppLanguage.English);
        store.Gemini = Failed();
        var closed = 0;
        var status = new GeminiConnectionStatus(Context(store), beforeConnect: () => closed++);
        ConnectRendering.Host(status, store.Settings);
        var row = new GeminiAccountRow(Context(store));
        ConnectRendering.Host(row, store.Settings);

        Click(ConnectRendering.ById<Button>(status, "gemini-connect-action"));
        Click(ConnectRendering.ById<Button>(row, "gemini-account-connect"));

        Assert.Equal((2, 1), (_actions.OpenedGemini, closed));
    });

    [Fact]
    public void ViewsFollowTheStoreWithoutBeingKeptAliveByIt() => ConnectUiThread.Run(() =>
    {
        var store = Store(AppLanguage.English);
        store.Gemini = Failed();
        var status = new GeminiConnectionStatus(Context(store));
        Assert.Equal(Visibility.Visible, status.Visibility);
        store.Gemini = Loaded();
        Assert.Equal(Visibility.Collapsed, status.Visibility);

        var abandoned = CreateAbandoned(store);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(abandoned.IsAlive);
    });

    [Fact]
    public void TheDetailsFollowTheConnection() => ConnectUiThread.Run(() =>
    {
        const string attempt = "attempt fixture";
        const string failure = "failure fixture";
        var details = new GeminiConnectionDetails(Context(Store(AppLanguage.English)));
        Assert.DoesNotContain(attempt, ShownTexts(details));

        _connection.RecoveryAttemptSummary = attempt;
        _connection.RefreshFailureSummary = failure;
        _connection.NotifyChanged();
        Assert.Contains(attempt, ShownTexts(details));
        Assert.Contains(failure, ShownTexts(details));

        _connection.RefreshFailureSummary = null;
        _connection.NotifyChanged();
        Assert.DoesNotContain(failure, ShownTexts(details));
    });

    [MouseFact]
    public void AClickOpensTheDetailsWithoutMovingResizingOrActivatingTheWidget() => ConnectUiThread.Run(async () =>
    {
        var store = Store(AppLanguage.English);
        var button = new GeminiWidgetStatusButton(Context(store));
        var presses = 0;
        var widget = Widget(store, button);
        widget.MouseLeftButtonDown += (_, _) => presses++;
        widget.Show();
        await ConnectUiThread.SettleAsync();
        var handle = new WindowInteropHelper(widget).Handle;
        var before = BoundsOf(handle);

        MouseEvent(button, UIElement.MouseLeftButtonDownEvent);
        Assert.Equal(0, presses);
        Assert.False(button.IsKeyboardFocused);
        Assert.False(button.IsOpen);
        MouseEvent(button, UIElement.MouseLeftButtonUpEvent);
        await ConnectUiThread.SettleAsync();
        Assert.True(button.IsOpen);
        Assert.Equal(280, button.Details!.ActualWidth);
        Assert.InRange(button.Details.ActualHeight, 1, 319);
        Assert.Equal(before, BoundsOf(handle));
        Assert.False(widget.IsActive);
        var popup = (FrameworkElement)button.Details.Parent;
        ConnectRendering.Render(popup, "details-popup");
        var top = button.Details.PointToScreen(default).Y - button.PointToScreen(new System.Windows.Point(0, 16)).Y;
        Assert.True(top >= 0 || top <= -button.Details.ActualHeight, $"The details cover the button: {top}");

        store.Gemini = Stale(isLoginRequired: true);
        await ConnectUiThread.SettleAsync();
        Assert.True(button.IsOpen);
        Assert.InRange(button.Details.ActualHeight, 1, 319);
        Assert.Equal(before, BoundsOf(handle));

        MouseEvent(button, UIElement.MouseLeftButtonDownEvent);
        MouseEvent(button, UIElement.MouseLeftButtonUpEvent);
        Assert.False(button.IsOpen);
        widget.Close();
    });

    [Fact]
    public void ConnectingFromTheDetailsClosesThem() => ConnectUiThread.Run(async () =>
    {
        var store = Store(AppLanguage.English);
        store.Gemini = ProviderState<GeminiUsageData>.NeedsLogin;
        var button = new GeminiWidgetStatusButton(Context(store));
        var widget = Widget(store, button);
        widget.Show();
        await ConnectUiThread.SettleAsync();
        Press(button);
        await ConnectUiThread.SettleAsync();

        Click(ConnectRendering.ById<Button>(button.Details!, "gemini-connect-action"));
        Assert.False(button.IsOpen);
        Assert.Equal(1, _actions.OpenedGemini);

        Press(button);
        Assert.True(button.IsOpen);
        widget.Close();
        await ConnectUiThread.SettleAsync();
        Assert.False(button.IsOpen);
    });

    [Fact]
    public void OnlyAPressOutsideIsReported() => ConnectUiThread.Run(async () =>
    {
        var reported = 0;
        using var watcher = new OutsideClickWatcher((x, _) => x < 100, () => reported++);
        Assert.True(watcher.IsActive);

        watcher.HandlePress(50, 0);
        await ConnectUiThread.SettleAsync();
        Assert.Equal(0, reported);

        watcher.HandlePress(150, 0);
        Assert.Equal(0, reported);
        await ConnectUiThread.SettleAsync();
        Assert.Equal(1, reported);

        watcher.Dispose();
        Assert.False(watcher.IsActive);
    });

    private void RenderRow(UsageStore store, string name)
    {
        var row = ConnectRendering.Host(new GeminiAccountRow(Context(store)), store.Settings);
        ConnectRendering.Layout(row, 340);
        ConnectRendering.Render(row, $"row-{store.Settings.Language}-{store.Settings.Appearance}-{name}");
        var texts = ConnectRendering.Descendants<TextBlock>(row).Where(text => text.IsVisible || text.ActualHeight > 0).ToArray();
        Assert.Equal(
            store.Gemini.IsLoaded,
            texts.Any(text => text.Text == store.PlanDisplayName(UsageProvider.Gemini) && text.ActualHeight > 0));
        Assert.InRange(row.DesiredSize.Height, 60, 80);
    }

    private static string[] ShownTexts(GeminiConnectionDetails details) =>
        [.. details.Lines.Children.OfType<TextBlock>()
            .Where(text => text.Visibility == Visibility.Visible)
            .Select(text => text.Text)];

    private static Window Widget(UsageStore store, GeminiWidgetStatusButton button) => new()
    {
        AllowsTransparency = true,
        Background = System.Windows.Media.Brushes.Transparent,
        Content = new Border { Child = button, Padding = new Thickness(20) },
        Height = 80,
        Resources = ConnectRendering.Resources(store.Settings),
        ShowActivated = false,
        ShowInTaskbar = false,
        Width = 240,
        WindowStyle = WindowStyle.None,
    };

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private WeakReference CreateAbandoned(UsageStore store) => new(new GeminiConnectionStatus(Context(store)));

    private static GeminiStatusContent ContentOf(UsageStore store, ProviderState<GeminiUsageData> state)
    {
        store.Gemini = state;
        return GeminiStatusContent.From(store);
    }

    private static UsageStore Store(
        AppLanguage language,
        AppearanceMode appearance = AppearanceMode.Light)
    {
        var settings = new AppSettings { Language = language, Appearance = appearance, Theme = ThemeKind.Daangn };
        return new UsageStore(settings, new ManualTimeProvider(UsageSamples.Now))
        {
            Gemini = Loaded(),
            GeminiUpdatedAt = UsageSamples.Now,
        };
    }

    private GeminiStatusContext Context(UsageStore store) => new(store, _connection, _actions);

    private static ProviderState<GeminiUsageData> Loaded() =>
        ProviderState<GeminiUsageData>.Loaded(UsageSamples.Gemini());

    private static ProviderState<GeminiUsageData> Reconnecting() =>
        new(ProviderStatus.Reconnecting, UsageSamples.Gemini());

    private static ProviderState<GeminiUsageData> Stale(bool isLoginRequired) => new(
        ProviderStatus.Stale,
        UsageSamples.Gemini(),
        new LocalizedMessage("gemini_network_error"),
        isLoginRequired);

    private static ProviderState<GeminiUsageData> Failed() =>
        ProviderState<GeminiUsageData>.Failed(new LocalizedMessage("gemini_network_error"));

    private static string Tooltip(GeminiWidgetStatusButton button) => Assert.IsType<string>(button.ToolTip);

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void MouseEvent(Button button, RoutedEvent routedEvent) =>
        button.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
        {
            RoutedEvent = routedEvent,
        });

    /// <summary>Presses the button as a screen reader does, which runs the same click.</summary>
    private static void Press(Button button)
    {
        var provider = (System.Windows.Automation.Provider.IInvokeProvider)
            UIElementAutomationPeer.CreatePeerForElement(button).GetPattern(PatternInterface.Invoke);
        provider.Invoke();
        button.Dispatcher.Invoke(static () => { }, System.Windows.Threading.DispatcherPriority.Input);
    }

    private static NativeBounds BoundsOf(nint window)
    {
        Assert.True(GetWindowRect(window, out var bounds));
        return bounds;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeBounds bounds);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeBounds(int Left, int Top, int Right, int Bottom);

    private sealed class RecordingActions : IAppActions
    {
        public int OpenedGemini { get; private set; }

        public void OpenGeminiConnection() => OpenedGemini++;

        public void Refresh() => throw new NotSupportedException();

        public void OpenSettings() => throw new NotSupportedException();

        public void OpenHistory() => throw new NotSupportedException();

        public void OpenCodexUsagePage() => throw new NotSupportedException();

        public void OpenClaudeLogin() => throw new NotSupportedException();

        public void DisconnectClaude() => throw new NotSupportedException();

        public void ShowFlyout() => throw new NotSupportedException();

        public void ToggleFlyout() => throw new NotSupportedException();

        public void ChooseCodexExecutable() => throw new NotSupportedException();

        public void ToggleWidgets() => throw new NotSupportedException();

        public void HideWidgets() => throw new NotSupportedException();

        public void HideWidget(WidgetPanelKind panel) => throw new NotSupportedException();

        public void ClearHistory() => throw new NotSupportedException();

        public void ToggleStartWithWindows() => throw new NotSupportedException();

        public void CheckForUpdates() => throw new NotSupportedException();

        public void OpenWebPage(Uri address) => throw new NotSupportedException();

        public void Quit() => throw new NotSupportedException();
    }
}

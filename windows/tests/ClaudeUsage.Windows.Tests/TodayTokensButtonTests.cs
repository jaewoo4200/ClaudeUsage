using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Opens the real popup from a fully transparent window that never takes the focus.</summary>
public sealed class TodayTokensButtonTests
{
    [Fact]
    public void AClickOpensTheDetailsAndTheNextOneClosesThem() => Run(host =>
    {
        var changes = 0;
        host.Button.IsOpenChanged += (_, _) => changes++;

        host.Click();
        Assert.True(host.Button.IsOpen);
        Assert.Equal(2_888_319.ToString("N0"), host.TotalText.Text);

        host.Click();
        Assert.False(host.Button.IsOpen);
        Assert.Equal(2, changes);
    });

    [Fact]
    public void ThePressThatClosedTheDetailsDoesNotOpenThemAgain() => Run(host =>
    {
        host.Click();

        // A press outside the popup closes it before the button sees the same press.
        host.Button.ClosePopup();
        host.PressAndClick();
        Assert.False(host.Button.IsOpen);

        host.Click();
        Assert.True(host.Button.IsOpen);
    });

    [Fact]
    public void EscapeClosesTheDetailsBeforeTheHostSeesTheKey() => Run(host =>
    {
        host.Click();

        Assert.False(host.SendEscape());
        Assert.False(host.Button.IsOpen);
        Assert.True(host.SendEscape());
    });

    [Fact]
    public void TheDetailsCloseWithTheirHost() => Run(host =>
    {
        host.Click();
        host.Window.Hide();
        Assert.False(host.Button.IsOpen);

        host.Window.Show();
        host.Click();
        Assert.True(host.Button.IsOpen);
        host.Box.Child = null;
        TokenControlHost.Pump();
        Assert.False(host.Button.IsOpen);
    });

    [Fact]
    public void ALinkClosesTheDetailsBeforeThePageOpens() => Run(host =>
    {
        host.Click();
        var link = (Hyperlink)host.CostSection.FindName("OpenAILink");

        link.DoClick();

        Assert.False(host.Button.IsOpen);
        Assert.Single(host.Actions.OpenedPages);
    });

    [Fact]
    public void AScaledButtonOpensDetailsOfNormalSizeBesideIt() => Run(host =>
    {
        host.Click();

        var view = host.View;
        var dpi = VisualTreeHelper.GetDpi(view).DpiScaleX;
        var topLeft = view.PointToScreen(default);
        var bottomRight = view.PointToScreen(new System.Windows.Point(view.ActualWidth, view.ActualHeight));
        Assert.Equal(310 * dpi, bottomRight.X - topLeft.X, 0);
        Assert.Equal(view.ActualHeight * dpi, bottomRight.Y - topLeft.Y, 0);

        var button = host.Button;
        var buttonTop = button.PointToScreen(default).Y;
        var buttonBottom = button.PointToScreen(new System.Windows.Point(0, button.ActualHeight)).Y;
        Assert.True(
            topLeft.Y >= buttonBottom || bottomRight.Y <= buttonTop,
            $"The details at {topLeft} - {bottomRight} cover the button at {buttonTop} - {buttonBottom}.");
    });

    [Fact]
    public void ALanguageAndThemeChangeReachesTheOpenDetails() => Run(host =>
    {
        host.Click();
        var title = TokenControlHost.Descendants<TextBlock>(host.View).First();
        Assert.Equal("Tokens today", title.Text);
        var darkText = ((SolidColorBrush)title.Foreground).Color;

        host.Settings.Language = AppLanguage.Korean;
        host.Settings.Appearance = AppearanceMode.Dark;
        TokenControlHost.ApplyResources(host.Window, host.Settings);
        TokenControlHost.Pump();

        Assert.True(host.Button.IsOpen);
        Assert.Equal("오늘 토큰", title.Text);
        Assert.NotEqual(darkText, ((SolidColorBrush)title.Foreground).Color);
        Assert.Contains(
            TokenControlHost.Descendants<SingleElementPanel>(host.View),
            panel => AutomationProperties.GetName(panel).Contains("이 PC의 Claude Code"));
    });

    [Fact]
    public void InputInTheDetailsNeverReachesTheHost() => Run(host =>
    {
        host.Click();
        var reached = 0;
        host.Window.AddHandler(UIElement.MouseLeftButtonDownEvent, new MouseButtonEventHandler((_, _) => reached++), true);
        host.Window.AddHandler(UIElement.PreviewMouseDownEvent, new MouseButtonEventHandler((_, _) => reached++), true);

        host.TotalText.RaiseEvent(Press(UIElement.PreviewMouseDownEvent));
        host.TotalText.RaiseEvent(Press(UIElement.MouseDownEvent));
        Assert.Equal(0, reached);
        Assert.False(host.Button.IsPressed);

        host.Button.RaiseEvent(Press(UIElement.PreviewMouseDownEvent));
        Assert.Equal(1, reached);
    });

    [Fact]
    public void TheButtonIsNamedAndShowsASumIconUnlessItGetsOtherContent() => Run(host =>
    {
        Assert.Equal("today-token-details-button", AutomationProperties.GetAutomationId(host.Button));
        Assert.Equal("Today's token details", AutomationProperties.GetName(host.Button));
        Assert.Equal("Today's token details", host.Button.ToolTip);
        Assert.Same(host.Button.Foreground, Assert.IsType<TokenSumIcon>(host.Button.Content).Stroke);

        Assert.True(ToolTipService.GetIsEnabled(host.Button));
        host.Click();
        Assert.False(ToolTipService.GetIsEnabled(host.Button));
    });

    private static MouseButtonEventArgs Press(RoutedEvent routedEvent) =>
        new(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = routedEvent };

    private static void Run(Action<Host> test) => WpfTestHost.Run(() =>
    {
        var host = new Host();
        try
        {
            test(host);
        }
        finally
        {
            host.Button.ClosePopup();
            host.Window.Close();
        }
    });

    private sealed class Host
    {
        public Host()
        {
            var store = new UsageStore(Settings, new ManualTimeProvider(UsageSamples.Now));
            TokenControlHost.LoadBoth(store);
            Button = new TodayTokensButton { Store = store, Actions = Actions, Width = 28, Height = 16 };
            Box = new Viewbox { Width = 84, Height = 48, Child = Button };
            Window = new Window
            {
                Width = 160,
                Height = 80,
                Opacity = 0,
                AllowsTransparency = true,
                WindowStyle = WindowStyle.None,
                ShowActivated = false,
                ShowInTaskbar = false,
                Content = Box,
            };
            TokenControlHost.ApplyResources(Window, Settings);
            Button.IsOpenChanged += (_, _) => HidePopup();
            Window.Show();
            TokenControlHost.Pump();
        }

        public AppSettings Settings { get; } = new()
        {
            Language = AppLanguage.English,
            Appearance = AppearanceMode.Light,
            UsageHistoryEnabled = true,
        };

        public PriceLinkActions Actions { get; } = new();

        public TodayTokensButton Button { get; }

        public Viewbox Box { get; }

        public Window Window { get; }

        public TodayTokensView View => Button.Popup!.View;

        public TextBlock TotalText => (TextBlock)View.FindName("TotalText");

        public TodayTokenCostSection CostSection => (TodayTokenCostSection)View.FindName("CostSection");

        public void Click()
        {
            // Every click is its own press, long after the last one.
            Thread.Sleep(120);
            PressAndClick();
        }

        public void PressAndClick()
        {
            Button.RaiseEvent(Press(UIElement.PreviewMouseDownEvent));
            var peer = UIElementAutomationPeer.CreatePeerForElement(Button);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            TokenControlHost.Pump();
        }

        /// <returns>Whether the key went on to normal processing.</returns>
        public bool SendEscape()
        {
            var isProcessed = false;
            var source = PresentationSource.FromVisual(Window)!;
            var key = new System.Windows.Input.KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape)
            {
                RoutedEvent = Keyboard.PreviewKeyDownEvent,
            };
            ProcessInputEventHandler watch = (_, e) => isProcessed |= ReferenceEquals(e.StagingItem.Input, key);
            InputManager.Current.PostProcessInput += watch;
            _ = InputManager.Current.ProcessInput(key);
            InputManager.Current.PostProcessInput -= watch;
            return isProcessed;
        }

        // The popup has a window of its own, which must stay as invisible as the host.
        private void HidePopup() => Button.Popup!.Child.Opacity = 0;
    }
}

using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using ClaudeUsage.Windows.Views.Widgets;
using Forms = System.Windows.Forms;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClaudeUsage.Windows.Tests;

/// <summary>The widget window with a real, fully transparent native window.</summary>
public sealed class FloatingWidgetWindowTests
{
    private const uint MouseActivate = 0x0021;
    private const int ExtendedStyle = -20;
    private const int ToolWindow = 0x80;
    private const uint NoSizeNoOrderNoActivate = 0x0001 | 0x0004 | 0x0010;

    private static Rectangle WorkArea => Forms.Screen.PrimaryScreen!.WorkingArea;

    [Fact]
    public void ShowingAndClickingNeverMakesTheWidgetActive() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);

        Assert.False(window.ShowActivated);
        Assert.False(window.IsActive);
        Assert.NotEqual(Handle(window), GetActiveWindow());
        const nint doNotActivate = 3;
        Assert.Equal(doNotActivate, SendMessage(Handle(window), MouseActivate, 0, 0));

        window.ShowInFront();
        Settle(window);
        Assert.False(window.IsActive);
        window.CloseByHost();
    });

    [Fact]
    public void TheWindowHasRoomForTheShadowOfTheCard() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);

        var inset = Assert.IsType<WidgetContentHost>(window.FindName("WidgetWindowInset"));
        Assert.Equal(new Thickness(WidgetPlacement.ShadowInset), inset.Margin);
        var shadow = Assert.IsType<DropShadowEffect>(
            Assert.IsType<System.Windows.Controls.Border>(window.FindName("WidgetShadowHost")).Effect);
        Assert.Equal(18, shadow.BlurRadius);
        Assert.Equal(4, shadow.ShadowDepth);
        Assert.Equal(0.24, shadow.Opacity, precision: 3);
        Assert.Equal(20, FloatingWidgetWindow.WorkAreaMargin + WidgetPlacement.ShadowInset);
        Assert.Equal(new System.Windows.Size(240, window.View.CurrentLayout.ActualHeight), window.View.CurrentLayout.RenderSize);
        AssertFitsCard(window);
        window.CloseByHost();
    });

    [Fact]
    public void ANewWidgetStandsAtTheTopRightAndIsSavedWhenItCloses() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        var bounds = Bounds(window);
        var screen = Forms.Screen.FromHandle(Handle(window));
        var margin = (int)Math.Ceiling(FloatingWidgetWindow.WorkAreaMargin * Scale(window));

        Assert.Equal(screen.WorkingArea.Right - margin, bounds.Right);
        Assert.Equal(screen.WorkingArea.Top + margin, bounds.Top);
        Assert.Empty(surface.Settings.WidgetPositions);
        Assert.Equal(0, surface.Saves);

        window.CloseByHost();

        AssertSaved(surface, WidgetPositionKeys.Combined, bounds);
        Assert.Equal(1, surface.Saves);
    });

    [Fact]
    public void APositionOutsideOfEveryMonitorIsBroughtBack() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        surface.Settings.WidgetPositions[WidgetPositionKeys.Combined] = At(WorkArea.Right + 10_000, WorkArea.Bottom + 10_000);

        var window = Show(surface);

        AssertInsideWorkArea(window);
        window.CloseByHost();
    });

    [Fact]
    public void AMovedWidgetComesBackToTheSamePixels() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        Move(window, WorkArea.Left + 137, WorkArea.Top + 91);
        var moved = Bounds(window);

        window.CloseByHost();
        var restored = Show(surface);

        Assert.Equal(moved, Bounds(restored));
        restored.CloseByHost();
    });

    [Fact]
    public void SeparateWidgetsKeepTheirOwnPlaces() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface(WidgetLayoutMode.Separate);
        var claude = Show(surface, WidgetPanelKind.Claude);
        var codex = Show(surface, WidgetPanelKind.Codex);
        Move(claude, WorkArea.Left + 50, WorkArea.Top + 60);
        Move(codex, WorkArea.Left + 400, WorkArea.Top + 90);
        Rectangle[] places = [Bounds(claude), Bounds(codex)];

        claude.CloseByHost();
        codex.CloseByHost();

        AssertSaved(surface, WidgetPositionKeys.Claude, places[0]);
        AssertSaved(surface, WidgetPositionKeys.Codex, places[1]);
        Assert.False(surface.Settings.WidgetPositions.ContainsKey(WidgetPositionKeys.Combined));
        claude = Show(surface, WidgetPanelKind.Claude);
        codex = Show(surface, WidgetPanelKind.Codex);
        Assert.Equal(places, new[] { Bounds(claude), Bounds(codex) });
        claude.CloseByHost();
        codex.CloseByHost();
    });

    [Fact]
    public void AnotherLayoutKeepsTheTopLeftCornerAndSavesNoPlace() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        Move(window, WorkArea.Left + 40, WorkArea.Top + 40);
        var stacked = Bounds(window);

        surface.Settings.WidgetLayout = WidgetLayoutMode.Horizontal;
        Settle(window);

        var horizontal = Bounds(window);
        Assert.Equal(stacked.Location, horizontal.Location);
        Assert.Equal((int)Math.Ceiling(504 * Scale(window)), horizontal.Width);
        AssertFitsCard(window);
        Assert.Empty(surface.Settings.WidgetPositions);

        surface.Settings.WidgetLayout = WidgetLayoutMode.Stacked;
        Settle(window);
        Assert.Equal(stacked, Bounds(window));
        window.CloseByHost();
    });

    [Fact]
    public void AWidgetThatGrowsAtTheEdgeMovesIntoTheWorkArea() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        AssertInsideWorkArea(window);

        surface.Settings.WidgetLayout = WidgetLayoutMode.Horizontal;
        Settle(window);

        AssertInsideWorkArea(window);
        AssertFitsCard(window);
        window.CloseByHost();
    });

    [Fact]
    public void TheSizeWaitsUntilTheUserLetsGoAndThenUsesTheNewestOne() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        Move(window, WorkArea.Left + 40, WorkArea.Top + 40);
        var before = Bounds(window);
        window.Interaction.Press(new System.Windows.Point(30, 30), canDrag: true);

        surface.Settings.WidgetLayout = WidgetLayoutMode.Horizontal;
        Settle(window);
        surface.Settings.GeminiVisible = true;
        Settle(window);
        Assert.Equal(before, Bounds(window));

        window.FinishInteraction();
        Settle(window);

        Assert.Equal(before.Location, Bounds(window).Location);
        Assert.Equal((int)Math.Ceiling(740 * Scale(window)), Bounds(window).Width);
        Assert.Empty(surface.Settings.WidgetPositions);
        window.CloseByHost();
    });

    [Fact]
    public void ImpossibleSizesAreIgnored() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        var before = Bounds(window);

        window.RequestContentSize(new System.Windows.Size(double.NaN, 300));
        window.RequestContentSize(new System.Windows.Size(300, double.PositiveInfinity));
        window.RequestContentSize(new System.Windows.Size(0, 0));

        Assert.Equal(before, Bounds(window));
        window.CloseByHost();
    });

    [Fact]
    public void ADragIsSavedOnceWhenItEnds() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        window.Interaction.Press(new System.Windows.Point(30, 30), canDrag: true);
        Assert.True(window.Interaction.TryStartDrag(new System.Windows.Point(60, 60)));
        Move(window, WorkArea.Left + 222, WorkArea.Top + 111);

        window.FinishInteraction();
        window.FinishInteraction();

        Assert.Equal(1, surface.Saves);
        AssertSaved(surface, WidgetPositionKeys.Combined, Bounds(window));
        window.CloseByHost();
    });

    [Fact]
    public void AWidgetDroppedAcrossAnEdgeStaysThereWhileItsMonitorIsTheSame() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        Drop(window, WorkArea.Right - (Bounds(window).Width / 2), WorkArea.Top - 12);
        var dropped = Bounds(window);

        window.QueuePlacementCheck();
        Settle(window);
        surface.Store.NotifyChanged();
        Settle(window);

        Assert.Equal(dropped, Bounds(window));
        window.CloseByHost();
        AssertSaved(surface, WidgetPositionKeys.Combined, dropped);
    });

    [Fact]
    public void AnotherWorkAreaMovesAWidgetDroppedAcrossAnEdgeOnlyUntilItIsReachable() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var area = WorkArea;
        var window = Show(surface, area: () => area);
        var scale = Scale(window);
        Drop(window, WorkArea.Right - (Bounds(window).Width / 2), WorkArea.Top + 100);
        var dropped = Bounds(window);

        // A taskbar comes to the bottom and leaves the widget where it is.
        area = area with { Height = area.Height - 48 };
        window.QueuePlacementCheck();
        Settle(window);
        Assert.Equal(dropped, Bounds(window));

        area = area with { Width = area.Width - 400 };
        window.QueuePlacementCheck();
        Settle(window);
        Assert.Equal(area.Right - (int)Math.Ceiling(52 * scale), Bounds(window).Left);
        Assert.Equal(dropped.Top, Bounds(window).Top);
        window.CloseByHost();
    });

    [Fact]
    public void AWidgetInsideTheWorkAreaStaysInsideWhenItBecomesSmaller() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var area = WorkArea;
        var window = Show(surface, area: () => area);
        var margin = (int)Math.Ceiling(FloatingWidgetWindow.WorkAreaMargin * Scale(window));
        Drop(window, WorkArea.Right - Bounds(window).Width - margin, WorkArea.Top + 100);

        area = area with { Width = area.Width - 400 };
        window.QueuePlacementCheck();
        Settle(window);

        Assert.Equal(area.Right - margin, Bounds(window).Right);
        Assert.Equal(WorkArea.Top + 100, Bounds(window).Top);
        window.CloseByHost();
    });

    [Fact]
    public void ANewSizeBringsAWidgetDroppedAcrossAnEdgeBack() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        Drop(window, WorkArea.Right - (Bounds(window).Width / 2), WorkArea.Top - 12);

        surface.Settings.WidgetLayout = WidgetLayoutMode.Horizontal;
        Settle(window);

        AssertInsideWorkArea(window);
        AssertFitsCard(window);
        window.CloseByHost();
    });

    [Fact]
    public void ADraggedWidgetStaysUnderThePointerWithoutBecomingActive() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var pointer = System.Drawing.Point.Empty;
        var window = Show(surface, pointer: () => pointer);
        var scale = Scale(window);
        window.Interaction.Press(new System.Windows.Point(60, 40), canDrag: true);

        pointer = new System.Drawing.Point(WorkArea.Left + 500, WorkArea.Top + 300);
        window.HandlePointer(new System.Windows.Point(61, 40));
        Assert.NotEqual(At(pointer, scale), Bounds(window).Location);
        window.HandlePointer(new System.Windows.Point(80, 60));
        Assert.Equal(At(pointer, scale), Bounds(window).Location);
        pointer.Offset(-120, 35);
        window.HandlePointer(new System.Windows.Point(60, 40));
        Assert.Equal(At(pointer, scale), Bounds(window).Location);
        window.FinishInteraction();
        window.HandlePointer(new System.Windows.Point(200, 200));

        Assert.Equal(At(pointer, scale), Bounds(window).Location);
        Assert.False(window.IsActive);
        Assert.NotEqual(Handle(window), GetActiveWindow());
        Assert.Equal(1, surface.Saves);
        AssertSaved(surface, WidgetPositionKeys.Combined, Bounds(window));
        window.CloseByHost();

        static System.Drawing.Point At(System.Drawing.Point pointer, double scale) => new(
            pointer.X - (int)Math.Round(60 * scale),
            pointer.Y - (int)Math.Round(40 * scale));
    });

    /// <summary>
    /// The same with mouse messages. It needs an unlocked desktop where no other window covers the
    /// widget, which nobody can promise for every run.
    /// </summary>
    [OptInFact("CLAUDEUSAGE_POINTER_TEST")]
    public void MouseMessagesDragTheWidgetWithoutMakingItActive() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var pointer = new System.Drawing.Point(WorkArea.Left + 260, WorkArea.Top + 120);
        var window = Show(surface, pointer: () => pointer);
        Move(window, WorkArea.Left + 200, WorkArea.Top + 100);
        MakeReachable(window);
        var start = Bounds(window);
        using var messages = new PostedPointer(Handle(window));

        messages.Press(60, 20);
        Settle(window);
        Assert.True(window.Interaction.IsActive);
        pointer.Offset(90, 70);
        messages.MoveTo(150, 90);
        Settle(window);
        Assert.True(window.Interaction.IsDragging);
        messages.Release(60, 20);
        Settle(window);

        Assert.False(window.Interaction.IsActive);
        Assert.False(window.IsActive);
        Assert.NotEqual(Handle(window), GetActiveWindow());
        Assert.Equal(new System.Drawing.Point(start.X + 90, start.Y + 70), Bounds(window).Location);
        AssertSaved(surface, WidgetPositionKeys.Combined, Bounds(window));
        window.CloseByHost();
    });

    /// <summary>A WPF button asks for the focus when it is pressed, which would activate its window.</summary>
    [OptInFact("CLAUDEUSAGE_POINTER_TEST")]
    public void MouseMessagesPressAButtonWithoutMakingTheWidgetActive() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        MakeReachable(window);
        var button = WpfTestHost.Descendants<System.Windows.Controls.Button>(window)
            .Single(candidate => System.Windows.Automation.AutomationProperties.GetAutomationId(candidate) == "widget-hide");
        var scale = Scale(window);
        var center = button.TranslatePoint(new System.Windows.Point(11, 11), window);
        using var messages = new PostedPointer(Handle(window));

        messages.Press((int)(center.X * scale), (int)(center.Y * scale));
        Settle(window);
        Assert.True(button.IsPressed);
        Assert.False(window.IsActive);
        messages.Release((int)(center.X * scale), (int)(center.Y * scale));
        Settle(window);

        Assert.Equal([WidgetPanelKind.Combined], surface.Actions.HiddenWidgets);
        Assert.False(window.IsActive);
        Assert.NotEqual(Handle(window), GetActiveWindow());
        window.CloseByHost();
    });

    [OptInFact("CLAUDEUSAGE_POINTER_TEST")]
    public void ADoubleClickOnTheCardOpensTheSettings() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        MakeReachable(window);
        using var messages = new PostedPointer(Handle(window));

        for (var click = 0; click < 2; click++)
        {
            Assert.DoesNotContain(nameof(IAppActions.OpenSettings), surface.Actions.Calls);
            messages.Press(60, 20);
            Settle(window);
            messages.Release(60, 20);
            Settle(window);
        }

        Assert.Equal([nameof(IAppActions.OpenSettings)], surface.Actions.Calls);
        Assert.False(window.Interaction.IsActive);
        window.CloseByHost();
    });

    [Theory]
    [InlineData(Key.Escape, nameof(IAppActions.HideWidget))]
    [InlineData(Key.F2, nameof(IAppActions.OpenSettings))]
    public void KeysWorkOnceTheWidgetHasTheKeyboard(Key key, string expected) => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        var pressed = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window), 0, key)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
        };

        window.View.RaiseEvent(pressed);

        Assert.True(pressed.Handled);
        Assert.Equal([expected], surface.Actions.Calls);
        window.CloseByHost();
    });

    [Fact]
    public void OnlyNormalWidgetsSaveTheirPlace() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        foreach (var mode in new[] { WidgetWindowMode.Diagnostic, WidgetWindowMode.Standalone })
        {
            Show(surface, mode: mode).CloseByHost();
        }

        Assert.Empty(surface.Settings.WidgetPositions);
        Assert.Equal(0, surface.Saves);
    });

    [Fact]
    public void TheLevelFollowsTheSettingAndTheWindowIsNotInTheTaskSwitcher() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        surface.Settings.WidgetAlwaysOnTop = true;
        var window = Show(surface);

        Assert.True(window.Topmost);
        Assert.NotEqual(0, GetWindowLong(Handle(window), ExtendedStyle) & ToolWindow);
        surface.Settings.WidgetAlwaysOnTop = false;
        Assert.False(window.Topmost);
        window.CloseByHost();
    });

    [Fact]
    public void ClosingTheWindowInAnotherWayHidesTheWidget() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface, WidgetPanelKind.Codex);

        window.Close();
        Settle(window);

        Assert.True(window.IsVisible);
        Assert.Equal([WidgetPanelKind.Codex], surface.Actions.HiddenWidgets);
        window.CloseByHost();
    });

    [Fact]
    public void AWidgetThatEndsWithTheAppIsNotSwitchedOff() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        var bounds = Bounds(window);

        window.Close();
        window.CloseByHost();
        Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

        Assert.Empty(surface.Actions.HiddenWidgets);
        AssertSaved(surface, WidgetPositionKeys.Combined, bounds);
    });

    [Fact]
    public void AClosedWidgetReleasesItsContent() => WpfTestHost.Run(() =>
    {
        using var surface = CreateSurface();
        var window = Show(surface);
        var section = WpfTestHost.Descendants<ProviderWidgetSection>(window).First();

        window.CloseByHost();

        Assert.Null(section.Rows);
        Assert.Null(((System.Windows.Controls.ContentControl)window.FindName("WidgetHost")).Content);
        surface.Settings.WidgetLayout = WidgetLayoutMode.Paged;
        Assert.IsType<StackedWidgetLayout>(window.View.CurrentLayout);
    });

    private static SurfaceFixture CreateSurface(WidgetLayoutMode layout = WidgetLayoutMode.Stacked) =>
        new(WidgetViewFixture.CreateSettings(layout));

    private static FloatingWidgetWindow Show(
        SurfaceFixture surface,
        WidgetPanelKind kind = WidgetPanelKind.Combined,
        WidgetWindowMode mode = WidgetWindowMode.Normal,
        Func<System.Drawing.Point>? pointer = null,
        Func<Rectangle>? area = null)
    {
        var window = new FloatingWidgetWindow(surface.Context, kind, mode)
        {
            Opacity = 0,
            PointerPosition = pointer ?? (static () => System.Drawing.Point.Empty),
            PlacementOf = handle =>
            {
                var placement = WidgetPlacement.On(Forms.Screen.FromHandle(handle));
                return area is null ? placement : placement with { WorkArea = area() };
            },
        };
        ThemeResourceManager.ApplyResources(window.Resources, surface.Settings, highContrast: false);
        window.Show();
        Settle(window);
        return window;
    }

    /// <summary>Windows finds only a window that is at least a little visible, after it was drawn.</summary>
    private static void MakeReachable(Window window)
    {
        window.Opacity = 0.02;
        Settle(window);
        Thread.Sleep(200);
        Settle(window);
    }

    private static void Settle(Window window)
    {
        window.UpdateLayout();
        window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
    }

    private static nint Handle(Window window) => new WindowInteropHelper(window).Handle;

    private static double Scale(Window window) => System.Windows.Media.VisualTreeHelper.GetDpi(window).DpiScaleX;

    private static Rectangle Bounds(Window window) => WidgetWindowNative.BoundsOf(Handle(window))!.Value;

    private static void Move(Window window, int left, int top)
    {
        Assert.True(SetWindowPos(Handle(window), 0, left, top, 0, 0, NoSizeNoOrderNoActivate));
        Settle(window);
        Assert.Equal(new System.Drawing.Point(left, top), Bounds(window).Location);
    }

    /// <summary>Drags the widget to a place and lets it go there.</summary>
    private static void Drop(FloatingWidgetWindow window, int left, int top)
    {
        window.Interaction.Press(new System.Windows.Point(30, 30), canDrag: true);
        Assert.True(window.Interaction.TryStartDrag(new System.Windows.Point(60, 60)));
        Move(window, left, top);
        window.FinishInteraction();
        Settle(window);
        Assert.Equal(new System.Drawing.Point(left, top), Bounds(window).Location);
    }

    private static WidgetWindowPosition At(int left, int top) => new()
    {
        Left = left,
        Top = top,
        MonitorDeviceName = Forms.Screen.PrimaryScreen!.DeviceName,
    };

    private static void AssertSaved(SurfaceFixture surface, string key, Rectangle bounds)
    {
        var saved = surface.Settings.WidgetPositions[key];
        Assert.Equal(bounds.Location, new System.Drawing.Point(saved.Left, saved.Top));
        Assert.Equal(Forms.Screen.FromRectangle(bounds).DeviceName, saved.MonitorDeviceName, ignoreCase: true);
    }

    /// <summary>The native window is the card, in whole units, with 12 units around it.</summary>
    private static void AssertFitsCard(FloatingWidgetWindow window)
    {
        var card = window.View.CurrentLayout.RenderSize;
        var scale = Scale(window);
        Assert.Equal((Math.Ceiling(card.Width) + 24) * scale, Bounds(window).Width, tolerance: 1);
        Assert.Equal((Math.Ceiling(card.Height) + 24) * scale, Bounds(window).Height, tolerance: 1);
    }

    private static void AssertInsideWorkArea(Window window)
    {
        var area = Forms.Screen.FromHandle(Handle(window)).WorkingArea;
        var margin = (int)(FloatingWidgetWindow.WorkAreaMargin * Scale(window));
        area.Inflate(-margin, -margin);
        Assert.True(area.Contains(Bounds(window)), $"{Bounds(window)} is not inside {area}");
    }

    /// <summary>
    /// Sends mouse messages to one window. The button counts as pressed only for the test thread,
    /// so neither the real pointer nor another app is touched.
    /// </summary>
    private sealed class PostedPointer(nint window) : IDisposable
    {
        private const uint Move = 0x0200;
        private const uint Down = 0x0201;
        private const uint Up = 0x0202;
        private const nint LeftButton = 1;

        public void Press(int x, int y)
        {
            // WPF ignores messages while the real pointer is elsewhere, unless the window captured it.
            SetPressed(true);
            _ = SetCapture(window);
            Post(Down, LeftButton, x, y);
        }

        public void MoveTo(int x, int y) => Post(Move, LeftButton, x, y);

        public void Release(int x, int y)
        {
            SetPressed(false);
            Post(Up, 0, x, y);
        }

        public void Dispose() => SetPressed(false);

        private static void SetPressed(bool isPressed)
        {
            var keys = new byte[256];
            Assert.True(GetKeyboardState(keys));
            keys[1] = (byte)(isPressed ? 0x80 : 0);
            Assert.True(SetKeyboardState(keys));
        }

        private void Post(uint message, nint buttons, int x, int y) =>
            _ = PostMessage(window, message, buttons, (y << 16) | (x & 0xFFFF));
    }

    [DllImport("user32.dll")]
    private static extern nint GetActiveWindow();

    [DllImport("user32.dll")]
    private static extern nint SetCapture(nint window);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(nint window, uint message, nint wordParameter, nint longParameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetKeyboardState(byte[] keys);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKeyboardState(byte[] keys);

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, uint message, nint wordParameter, nint longParameter);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong(nint window, int index);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
}

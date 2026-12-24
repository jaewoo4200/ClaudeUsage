using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeUsage.Windows.Services;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// Uses a real, invisible window. A size is chosen as Windows does it when the user drags an edge
/// or snaps the window, and "a setting changed" is sent only to this process.
/// </summary>
public sealed class WindowWorkAreaSizingBehaviorTests
{
    private static readonly Size Preferred = new(400, 300);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASizeTheUserChoseSurvivesAWindowsSettingChange(bool isDragged) => WpfTestHost.Run(() =>
    {
        using var stage = new Stage();

        stage.ChooseSize(520, 360, isDragged);
        stage.ChangeWindowsSetting();
        stage.ChangeWindowsSetting();

        AssertClose(new Size(520, 360), stage.ClientSize);
    });

    [Fact]
    public void ASizeTheUserChoseSurvivesAMonitorWithAnotherScaling() => WpfTestHost.Run(() =>
    {
        using var stage = new Stage();
        stage.ChooseSize(520, 360, isDragged: true);
        var chosen = stage.OuterSize;

        stage.ChangeScaling(1.5);
        var enlarged = stage.OuterSize;
        stage.ChangeScaling(1 / 1.5);

        AssertClose(chosen, enlarged);
        AssertClose(chosen, stage.OuterSize);
    });

    [Fact]
    public void AWindowTooTallForTheOtherScalingGetsItsPreferredSizeBack() => WpfTestHost.Run(() =>
    {
        using var stage = new Stage(new Size(Preferred.Width, Stage.RoomForClientHeight * 0.85));
        var preferred = stage.OuterSize;

        stage.ChangeScaling(1.5);
        stage.ChangeScaling(1 / 1.5);

        AssertClose(preferred, stage.OuterSize);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADragThatAlsoChangesTheScalingStillChoosesASize(bool isChosenFirst) => WpfTestHost.Run(() =>
    {
        using var stage = new Stage();
        Action choose = () => stage.ChooseSize(520, 360, isDragged: false);
        Action rescale = () => stage.ChangeScaling(1.5);
        Size chosen = default;

        stage.Drag((isChosenFirst ? choose + rescale : rescale + choose) + (() => chosen = stage.OuterSize));
        stage.ChangeScaling(1 / 1.5);

        AssertClose(chosen, stage.OuterSize);
    });

    [Fact]
    public void ASizeTheUserChoseIsStillLimitedToTheWorkArea() => WpfTestHost.Run(() =>
    {
        using var stage = new Stage();
        stage.ChooseSize(520, 360, isDragged: true);

        stage.LimitHeight(330);
        stage.ChangeWindowsSetting();

        AssertClose(new Size(520, 330), stage.ClientSize);
    });

    [Fact]
    public void AWindowTheUserOnlyMovedGetsItsPreferredSizeBackWhenThereIsRoomAgain() => WpfTestHost.Run(() =>
    {
        using var stage = new Stage();
        stage.LimitHeight(260);
        stage.ChangeWindowsSetting();
        var limited = stage.ClientSize;
        stage.MoveByDragging();

        stage.LimitHeight(2_000);
        stage.ChangeWindowsSetting();

        AssertClose(new Size(400, 260), limited);
        AssertClose(Preferred, stage.ClientSize);
    });

    [Fact]
    public void MaximizingDoesNotChangeTheSizeTheWindowReturnsTo() => WpfTestHost.Run(() =>
    {
        using var stage = new Stage();
        stage.ChooseSize(520, 360, isDragged: true);

        stage.SetState(WindowState.Maximized);
        stage.ChangeWindowsSetting();
        stage.SetState(WindowState.Normal);
        stage.ChangeWindowsSetting();

        AssertClose(new Size(520, 360), stage.ClientSize);
    });

    private static void AssertClose(Size expected, Size actual)
    {
        Assert.InRange(actual.Width, expected.Width - 1.5, expected.Width + 1.5);
        Assert.InRange(actual.Height, expected.Height - 1.5, expected.Height + 1.5);
    }

    private sealed class Stage : IDisposable
    {
        private const uint EnterSizeMove = 0x0231;
        private const uint ExitSizeMove = 0x0232;
        private const uint SettingChange = 0x001A;
        private const uint DpiChange = 0x02E0;
        private const uint NoSize = 0x0001;
        private const uint NoMove = 0x0002;
        private const uint NoOrder = 0x0004;
        private const uint NoActivate = 0x0010;

        private readonly Window _window;

        public Stage(Size? preferredSize = null)
        {
            var preferred = preferredSize ?? Preferred;
            _window = new Window
            {
                Content = new Grid { Width = preferred.Width, Height = preferred.Height },
                SizeToContent = SizeToContent.WidthAndHeight,
                Opacity = 0,
                ShowActivated = false,
                ShowInTaskbar = false,
            };
            WindowWorkAreaSizingBehavior.SetPreferredClientWidth(_window, preferred.Width);
            WindowWorkAreaSizingBehavior.SetPreferredClientHeight(_window, preferred.Height);
            WindowWorkAreaSizingBehavior.SetMinimumClientWidth(_window, 200);
            WindowWorkAreaSizingBehavior.SetMinimumClientHeight(_window, 150);
            WindowWorkAreaSizingBehavior.SetIsEnabled(_window, true);
            _window.Show();
            Settle();
            AssertClose(preferred, ClientSize);
        }

        public static double RoomForClientHeight =>
            SystemParameters.WorkArea.Height - SystemParameters.WindowCaptionHeight;

        public Size ClientSize
        {
            get
            {
                Assert.True(GetClientRect(Handle, out var client));
                var scale = PresentationSource.FromVisual(_window)!.CompositionTarget.TransformFromDevice;
                return new Size(client.Right * scale.M11, client.Bottom * scale.M22);
            }
        }

        public Size OuterSize => new(_window.ActualWidth, _window.ActualHeight);

        private nint Handle => new WindowInteropHelper(_window).Handle;

        /// <summary>Dragging an edge is announced by Windows; snapping with the keyboard is not.</summary>
        public void ChooseSize(double clientWidth, double clientHeight, bool isDragged)
        {
            Assert.True(GetWindowRect(Handle, out var outer));
            Assert.True(GetClientRect(Handle, out var client));
            var scale = PresentationSource.FromVisual(_window)!.CompositionTarget.TransformToDevice;
            var width = (int)Math.Round(clientWidth * scale.M11) + outer.Right - outer.Left - client.Right;
            var height = (int)Math.Round(clientHeight * scale.M22) + outer.Bottom - outer.Top - client.Bottom;
            Reposition(0, 0, width, height, NoMove, isDragged);
        }

        public void Drag(Action whileTheButtonIsDown)
        {
            _ = SendMessage(Handle, EnterSizeMove, 0, 0);
            whileTheButtonIsDown();
            _ = SendMessage(Handle, ExitSizeMove, 0, 0);
            Settle();
        }

        public void MoveByDragging()
        {
            Assert.True(GetWindowRect(Handle, out var outer));
            Reposition(outer.Left + 15, outer.Top + 10, 0, 0, NoSize, isDragged: true);
        }

        /// <summary>Acts like a work area that leaves room for this client height only.</summary>
        public void LimitHeight(double clientHeight)
        {
            var screen = System.Windows.Forms.Screen.FromHandle(Handle).WorkingArea;
            Assert.True(GetWindowRect(Handle, out var outer));
            Assert.True(GetClientRect(Handle, out var client));
            var scale = PresentationSource.FromVisual(_window)!.CompositionTarget.TransformToDevice;
            var outerHeight = (clientHeight * scale.M22) + outer.Bottom - outer.Top - client.Bottom;
            WindowWorkAreaSizingBehavior.SetPhysicalMarginPixels(
                _window,
                Math.Max(12, (screen.Height - outerHeight) / 2));
        }

        public void SetState(WindowState state)
        {
            _window.WindowState = state;
            Settle();
        }

        /// <summary>Sends what Windows sends when the window arrives on another monitor.</summary>
        public void ChangeScaling(double factor)
        {
            Assert.True(GetWindowRect(Handle, out var outer));
            var dpi = (int)Math.Round(VisualTreeHelper.GetDpi(_window).PixelsPerInchX * factor);
            var suggested = outer with
            {
                Right = outer.Left + (int)Math.Round((outer.Right - outer.Left) * factor),
                Bottom = outer.Top + (int)Math.Round((outer.Bottom - outer.Top) * factor),
            };
            _ = SendMessage(Handle, DpiChange, (dpi << 16) | dpi, ref suggested);
            Settle();
        }

        public void ChangeWindowsSetting()
        {
            var isAnnounced = false;
            void OnChanged(object sender, UserPreferenceChangedEventArgs change) => isAnnounced = true;

            SystemEvents.UserPreferenceChanged += OnChanged;
            try
            {
                Assert.All(BroadcastWindows(), window => SendMessage(window, SettingChange, 0, 0));
                Assert.True(SpinWait.SpinUntil(
                    () =>
                    {
                        Settle();
                        return isAnnounced;
                    },
                    TimeSpan.FromSeconds(5)));
            }
            finally
            {
                SystemEvents.UserPreferenceChanged -= OnChanged;
            }

            Settle();
        }

        public void Dispose() => _window.Close();

        private void Reposition(int left, int top, int width, int height, uint flags, bool isDragged)
        {
            if (isDragged)
            {
                _ = SendMessage(Handle, EnterSizeMove, 0, 0);
            }

            Assert.True(SetWindowPos(Handle, 0, left, top, width, height, flags | NoOrder | NoActivate));
            if (isDragged)
            {
                _ = SendMessage(Handle, ExitSizeMove, 0, 0);
            }

            Settle();
        }

        private void Settle()
        {
            _window.UpdateLayout();
            _window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
        }

        /// <summary>The windows through which .NET hears about settings in this process.</summary>
        private static List<nint> BroadcastWindows()
        {
            var found = new List<nint>();
            _ = EnumWindows(
                (window, parameter) =>
                {
                    var name = new StringBuilder(256);
                    _ = GetClassName(window, name, name.Capacity);
                    _ = GetWindowThreadProcessId(window, out var process);
                    if (process == Environment.ProcessId
                        && name.ToString().StartsWith(".NET-BroadcastEventWindow", StringComparison.Ordinal))
                    {
                        found.Add(window);
                    }

                    return true;
                },
                0);
            Assert.NotEmpty(found);
            return found;
        }
    }

    private delegate bool EnumerateWindow(nint window, nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumerateWindow callback, nint parameter);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out int process);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, StringBuilder name, int length);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParameter, nint longParameter);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParameter, ref NativeRect rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeRect rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint window, out NativeRect rectangle);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint window,
        nint insertAfter,
        int left,
        int top,
        int width,
        int height,
        uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}

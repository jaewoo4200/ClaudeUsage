using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Widgets;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// One floating widget. A click never makes it the active window, so the user can go on typing
/// elsewhere. The size follows the card, but only after the user let go of the widget.
/// </summary>
public partial class FloatingWidgetWindow : Window
{
    /// <summary>The distance of the transparent window from the edges of the work area.</summary>
    internal const int WorkAreaMargin = (int)(WidgetPlacement.CardMargin - WidgetPlacement.ShadowInset);

    private const double SmallestSizeChange = 0.5;

    private readonly SurfaceContext _context;
    private readonly AppSettings _settings;
    private readonly WidgetWindowMode _mode;
    private readonly WidgetWindowSlot _slot;
    private readonly WidgetInteraction _interaction = new();
    private readonly WidgetView _view;
    private WpfSize? _requestedSize;
    private WpfSize _cardSize;
    private nint _handle;
    private bool _isPlaced;

    // The user dropped it at an edge or across one, where a widget does not go by itself.
    private bool _isAcrossEdge;
    private bool _isClosedByHost;
    private bool _isClosed;

    public FloatingWidgetWindow(SurfaceContext context, WidgetPanelKind panelKind, WidgetWindowMode mode)
        : this(context, panelKind, mode, WidgetWindowSlot.Only)
    {
    }

    /// <param name="slot">Decides the place of a window that was never moved.</param>
    internal FloatingWidgetWindow(
        SurfaceContext context,
        WidgetPanelKind panelKind,
        WidgetWindowMode mode,
        WidgetWindowSlot slot)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _settings = context.Settings;
        _mode = mode;
        _slot = slot;
        PanelKind = panelKind;
        PositionKey = panelKind.Provider() is { } provider
            ? WidgetPositionKeys.For(provider)
            : WidgetPositionKeys.Combined;

        InitializeComponent();
        _view = new WidgetView(context, panelKind, _interaction, RequestHide);
        WidgetHost.Content = _view;
        Topmost = _settings.WidgetAlwaysOnTop;
        if (mode == WidgetWindowMode.Standalone)
        {
            ShowInTaskbar = true;
            Title = panelKind.Provider() is { } shown
                ? $"ClaudeUsage — {shown} Widget"
                : "ClaudeUsage Widget";
        }

        AddHandler(
            MouseLeftButtonUpEvent,
            new MouseButtonEventHandler((_, _) => FinishInteraction()),
            handledEventsToo: true);
        WidgetWindowInset.LayoutUpdated += OnContentLayoutUpdated;
        DpiChanged += (_, _) => QueuePlacementCheck();
        _settings.PropertyChanged += OnSettingChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public WidgetPanelKind PanelKind { get; }

    public string PositionKey { get; }

    internal WidgetView View => _view;

    internal WidgetInteraction Interaction => _interaction;

    /// <summary>The pointer on the screen in physical pixels. Tests replace it.</summary>
    internal Func<System.Drawing.Point> PointerPosition { get; init; } = static () => Forms.Cursor.Position;

    /// <summary>The monitor a window is on. Tests replace it.</summary>
    internal Func<nint, WidgetPlacement> PlacementOf { get; init; } =
        static window => WidgetPlacement.On(Forms.Screen.FromHandle(window));

    /// <summary>Shows the window, or brings it before the others, without giving it the focus.</summary>
    public void ShowInFront()
    {
        if (!IsVisible)
        {
            Show();
        }

        WidgetWindowNative.BringForward(_handle);
    }

    /// <summary>Remembers the place and closes the window for good.</summary>
    internal void CloseByHost()
    {
        _isClosedByHost = true;
        Close();
    }

    /// <summary>
    /// Makes the window fit a card of this size and keeps its top left corner where it is. While
    /// the user holds the widget only the latest request is kept.
    /// </summary>
    internal void RequestContentSize(WpfSize content)
    {
        if (WidgetPlacement.CardSize(content) is not { } card)
        {
            return;
        }

        if (_interaction.IsActive)
        {
            _requestedSize = content;
            return;
        }

        if (Math.Abs(card.Width - _cardSize.Width) < SmallestSizeChange
            && Math.Abs(card.Height - _cardSize.Height) < SmallestSizeChange)
        {
            return;
        }

        _cardSize = card;
        FitIntoWorkArea();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_handle)?.AddHook(OnWindowMessage);
        if (_mode != WidgetWindowMode.Standalone)
        {
            WidgetWindowNative.MakeToolWindow(_handle);
        }

        PlaceForTheFirstTime();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        FinishInteraction();
        RememberPosition();
        if (_isClosedByHost)
        {
            return;
        }

        // Closing it by hand hides the widget. When the app ends, WPF closes the window all the
        // same, and then the request below must not switch the widgets off.
        e.Cancel = true;
        _ = Dispatcher.BeginInvoke(
            () =>
            {
                if (!_isClosed)
                {
                    RequestHide();
                }
            },
            DispatcherPriority.Background);
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _isClosed = true;
        WidgetWindowInset.LayoutUpdated -= OnContentLayoutUpdated;
        _settings.PropertyChanged -= OnSettingChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        StopWatchingMenu();
        WidgetHost.Content = null;
        _view.Dispose();
    }

    private void PlaceForTheFirstTime()
    {
        _settings.WidgetPositions.TryGetValue(PositionKey, out var saved);
        var placement = WidgetPlacement.On(FindScreen(saved));
        WidgetWindowInset.Limit = placement.Limit;
        WidgetWindowInset.Measure(new WpfSize(double.PositiveInfinity, double.PositiveInfinity));
        _cardSize = WidgetPlacement.CardSize(WidgetWindowInset.ContentSize)
            ?? WidgetPlacement.CardSize(new WpfSize(1, 1))!.Value;
        var bounds = saved is null
            ? placement.DefaultWindow(_cardSize, _slot)
            : placement.WindowAt(saved.Left, saved.Top, _cardSize);
        MoveTo(placement.Clamp(bounds));
        _isPlaced = true;
    }

    /// <summary>Follows a new size of the card. The whole card goes into the work area.</summary>
    private void FitIntoWorkArea()
    {
        _isAcrossEdge = false;
        FollowMonitor();
    }

    /// <summary>Accepts the place where the user let go of the widget.</summary>
    private void KeepWhereDropped()
    {
        if (CurrentPlace() is var (placement, window))
        {
            _isAcrossEdge = placement.Clamp(window) != window;
            FollowMonitor();
        }
    }

    /// <summary>
    /// Follows another monitor, work area or scaling. Nothing moves when they are as before, and a
    /// widget across an edge moves only as far as it takes to reach it.
    /// </summary>
    private void FollowMonitor()
    {
        if (CurrentPlace() is var (placement, window))
        {
            WidgetWindowInset.Limit = placement.Limit;
            MoveTo(_isAcrossEdge ? placement.KeepReachable(window) : placement.Clamp(window));
        }
    }

    private (WidgetPlacement Placement, Rectangle Window)? CurrentPlace()
    {
        if (!_isPlaced || WidgetWindowNative.BoundsOf(_handle) is not { } bounds)
        {
            return null;
        }

        var placement = PlacementOf(_handle);
        return (placement, placement.WindowAt(bounds.Left, bounds.Top, _cardSize));
    }

    private void MoveTo(Rectangle bounds)
    {
        if (WidgetWindowNative.BoundsOf(_handle) == bounds)
        {
            return;
        }

        WidgetWindowNative.SetBounds(_handle, bounds);

        // On a monitor with another scaling WPF first adapts the window by itself.
        if (WidgetWindowNative.BoundsOf(_handle) != bounds)
        {
            WidgetWindowNative.SetBounds(_handle, bounds);
        }
    }

    private void RememberPosition()
    {
        if (_mode != WidgetWindowMode.Normal
            || !_isPlaced
            || WidgetWindowNative.BoundsOf(_handle) is not { } bounds)
        {
            return;
        }

        _settings.WidgetPositions[PositionKey] = new WidgetWindowPosition
        {
            Left = bounds.Left,
            Top = bounds.Top,
            MonitorDeviceName = Forms.Screen.FromHandle(_handle).DeviceName,
        };
        _context.AutoSave.SaveNow();
    }

    private void RequestHide()
    {
        if (_mode != WidgetWindowMode.Standalone)
        {
            _context.Actions.HideWidget(PanelKind);
            return;
        }

        // The windows of this mode are the whole app.
        if (System.Windows.Application.Current is { Dispatcher.HasShutdownStarted: false } application)
        {
            _ = application.Dispatcher.BeginInvoke(application.Shutdown, DispatcherPriority.ApplicationIdle);
        }
    }

    private void OnContentLayoutUpdated(object? sender, EventArgs e)
    {
        if (_isPlaced && !_isClosedByHost)
        {
            RequestContentSize(WidgetWindowInset.ContentSize);
        }
    }

    /// <summary>
    /// Looks again at the monitor. Windows reports many changes, such as a new wallpaper, that
    /// leave it as it was.
    /// </summary>
    internal void QueuePlacementCheck()
    {
        if (!Dispatcher.HasShutdownStarted)
        {
            _ = Dispatcher.BeginInvoke(
                () =>
                {
                    if (!_interaction.IsActive)
                    {
                        FollowMonitor();
                    }
                },
                DispatcherPriority.Background);
        }
    }

    // Both events can arrive on a thread of their own.
    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => QueuePlacementCheck();

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        // Moving the taskbar changes the work area and counts as one of these.
        if (e.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.General)
        {
            QueuePlacementCheck();
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.WidgetAlwaysOnTop))
        {
            Topmost = _settings.WidgetAlwaysOnTop;
        }
    }

    private static Forms.Screen FindScreen(WidgetWindowPosition? saved)
    {
        if (saved is null)
        {
            return Forms.Screen.FromPoint(Forms.Cursor.Position);
        }

        return Forms.Screen.AllScreens.FirstOrDefault(screen => string.Equals(
                screen.DeviceName, saved.MonitorDeviceName, StringComparison.OrdinalIgnoreCase))
            ?? Forms.Screen.FromPoint(new System.Drawing.Point(saved.Left, saved.Top));
    }

    private static nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        if (message != WidgetWindowNative.MouseActivateMessage)
        {
            return 0;
        }

        handled = true;
        return WidgetWindowNative.DoNotActivate;
    }
}

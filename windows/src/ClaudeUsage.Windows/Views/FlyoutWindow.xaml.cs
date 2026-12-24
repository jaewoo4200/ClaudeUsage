using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views.Flyout;
using Microsoft.Win32;

namespace ClaudeUsage.Windows.Views;

internal enum FlyoutCloseAction
{
    Hide,
    Close,
    ShutdownApplication,
}

/// <summary>
/// The dropdown at the tray icons: companion, providers and a row of buttons. It opens next to the
/// taskbar and closes with Escape, on a click elsewhere or on the tray icon.
/// </summary>
public partial class FlyoutWindow : Window
{
    private const uint NoResizeNoReorderNoActivate = 0x0001 | 0x0004 | 0x0010;

    /// <summary>Everything around the scrolling part: top margin, line, gap, buttons, bottom margin.</summary>
    private const double FixedHeight = 20 + 1 + 14 + 16 + 20;

    private readonly AppSettings _settings;
    private readonly FlyoutSections _sections;
    private readonly FlyoutFooter _footer;
    private readonly ClosingPress _closingPress = new();
    private readonly double _tallestScroll;
    private System.Drawing.Point _openedFrom;
    private bool _isExiting;
    private bool _isPlacementQueued;

    public FlyoutWindow(SurfaceContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _settings = context.Settings;
        InitializeComponent();
        _tallestScroll = FlyoutScroll.MaxHeight;
        _sections = new FlyoutSections(context);
        _footer = new FlyoutFooter(context);
        SectionsHost.Child = _sections;
        FooterHost.Child = _footer;
        _ = new FlyoutFocusGuard(this, OnFocusLeft);
        DpiChanged += OnDpiChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    internal bool ForceKeepOpenForDiagnostics { get; set; }

    internal FlyoutSections ProviderSections => _sections;

    /// <summary>Opens or closes the flyout. For the tray icon, which reports a finished click.</summary>
    public void ToggleVisibility()
    {
        if (IsVisible)
        {
            Hide();
        }
        else if (!_closingPress.IsGoingOn)
        {
            ShowNearNotificationArea();
        }
    }

    public void ShowNearNotificationArea()
    {
        _openedFrom = TaskbarLocator.Pointer;

        // Placed before it appears, so it is never seen at its old place.
        _ = new WindowInteropHelper(this).EnsureHandle();
        Place();
        Show();
        Activate();

        FocusWindowItself();
        Place();
    }

    public void CloseForExit()
    {
        _isExiting = true;
        Close();
    }

    internal static FlyoutCloseAction ResolveCloseAction(
        bool isExiting,
        bool forceKeepOpenForDiagnostics) =>
        isExiting
            ? FlyoutCloseAction.Close
            : forceKeepOpenForDiagnostics
                ? FlyoutCloseAction.ShutdownApplication
                : FlyoutCloseAction.Hide;

    protected override void OnClosing(CancelEventArgs e)
    {
        switch (ResolveCloseAction(_isExiting, ForceKeepOpenForDiagnostics))
        {
            case FlyoutCloseAction.Hide:
                e.Cancel = true;
                Hide();
                return;
            case FlyoutCloseAction.ShutdownApplication:
                _isExiting = true;
                QueueApplicationShutdown();
                break;
            case FlyoutCloseAction.Close:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(e), "Unknown close action.");
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        DpiChanged -= OnDpiChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _closingPress.Stop();
        _footer.Dispose();
        _sections.Dispose();
        base.OnClosed(e);
    }

    /// <summary>Whatever has the focus gets a key first. Only what is left arrives here.</summary>
    protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
            return;
        }

        e.Handled = Scroll(e.Key);
    }

    /// <summary>
    /// WPF gives the focus back to the button that was used last. Every opening starts without one,
    /// and the window still receives Escape and the scrolling keys.
    /// </summary>
    private void FocusWindowItself()
    {
        FocusManager.SetFocusedElement(this, null);
        _ = Keyboard.Focus(this);
    }

    private static void QueueApplicationShutdown()
    {
        var application = System.Windows.Application.Current;
        if (application is not null
            && !application.Dispatcher.HasShutdownStarted
            && !application.Dispatcher.HasShutdownFinished)
        {
            _ = application.Dispatcher.BeginInvoke(
                application.Shutdown,
                DispatcherPriority.ApplicationIdle);
        }
    }

    /// <summary>The buttons are outside the scrolling part, so the keys are passed on to it.</summary>
    private bool Scroll(Key key)
    {
        if (FlyoutScroll.ScrollableHeight <= 0)
        {
            return false;
        }

        Action? scroll = key switch
        {
            Key.Up => FlyoutScroll.LineUp,
            Key.Down => FlyoutScroll.LineDown,
            Key.PageUp => FlyoutScroll.PageUp,
            Key.PageDown => FlyoutScroll.PageDown,
            Key.Home => FlyoutScroll.ScrollToTop,
            Key.End => FlyoutScroll.ScrollToBottom,
            _ => null,
        };
        scroll?.Invoke();
        return scroll is not null;
    }

    private void OnFocusLeft()
    {
        if (!IsVisible || ForceKeepOpenForDiagnostics || _settings.KeepFlyoutOpen)
        {
            return;
        }

        _closingPress.Begin();
        Hide();
    }

    private void OnDpiChanged(object sender, System.Windows.DpiChangedEventArgs e) => QueuePlacement();

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) => DispatchPlacement();

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.Desktop or UserPreferenceCategory.General)
        {
            DispatchPlacement();
        }
    }

    /// <summary>Windows reports system changes on a thread of its own.</summary>
    private void DispatchPlacement()
    {
        if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
        {
            _ = Dispatcher.BeginInvoke(QueuePlacement, DispatcherPriority.Background);
        }
    }

    private void QueuePlacement()
    {
        // A window the screenshot tools show by themselves has no place to return to.
        if (_isPlacementQueued || !IsVisible || SizeToContent != SizeToContent.Manual)
        {
            return;
        }

        _isPlacementQueued = true;
        _ = Dispatcher.BeginInvoke(() =>
        {
            _isPlacementQueued = false;
            if (IsVisible)
            {
                Place();
            }
        }, DispatcherPriority.Loaded);
    }

    private void Place()
    {
        var spot = TaskbarLocator.Locate(_openedFrom);
        SizeToContent = SizeToContent.Manual;
        Height = FlyoutPlacement.ResolveHeight(spot, _tallestScroll + FixedHeight);
        FlyoutScroll.MaxHeight = Height - FixedHeight;
        Panel.VerticalAlignment = spot.Edge == TaskbarEdge.Top ? VerticalAlignment.Top : VerticalAlignment.Bottom;
        var position = FlyoutPlacement.Place(spot, new System.Windows.Size(Width, Height));
        _ = SetWindowPos(
            new WindowInteropHelper(this).Handle,
            0,
            position.X,
            position.Y,
            0,
            0,
            NoResizeNoReorderNoActivate);
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(
        nint window,
        nint insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);
}

using System.Drawing;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views.Widgets;
using ContextMenu = System.Windows.Controls.ContextMenu;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Media3DVisual = System.Windows.Media.Media3D.Visual3D;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using WpfPoint = System.Windows.Point;

namespace ClaudeUsage.Windows.Views;

/// <summary>Dragging, keys and the context menu of a widget.</summary>
public partial class FloatingWidgetWindow
{
    private OutsideClickWatcher? _menuWatcher;

    /// <summary>
    /// Moves a held widget with the pointer. The window does this itself, because the move loop of
    /// Windows makes a window active when it ends.
    /// </summary>
    /// <param name="position">The pointer in device independent pixels of this window.</param>
    internal void HandlePointer(WpfPoint position)
    {
        _ = _interaction.TryStartDrag(position);
        if (!_interaction.IsDragging)
        {
            return;
        }

        // The scaling can change on the way to another monitor, so the grabbed point is kept and
        // not a distance in pixels.
        var scale = VisualTreeHelper.GetDpi(this);
        var pointer = PointerPosition();
        WidgetWindowNative.MoveTo(
            _handle,
            pointer.X - (int)Math.Round(_interaction.GrabPoint.X * scale.DpiScaleX),
            pointer.Y - (int)Math.Round(_interaction.GrabPoint.Y * scale.DpiScaleY));
    }

    /// <summary>The user let go: applies what waited for that and remembers a new place.</summary>
    internal void FinishInteraction()
    {
        if (!_interaction.IsActive)
        {
            return;
        }

        var requested = _requestedSize;
        _requestedSize = null;
        var wasDragged = _interaction.Finish();
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        if (wasDragged)
        {
            KeepWhereDropped();
        }

        if (requested is { } size)
        {
            RequestContentSize(size);
        }

        if (wasDragged)
        {
            RememberPosition();
        }
    }

    // A button must not take the focus of another app when it is clicked. Keyboard and assistive
    // technology may still move it here on purpose.
    protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnPreviewGotKeyboardFocus(e);
        if (!IsActive && Mouse.LeftButton == MouseButtonState.Pressed)
        {
            e.Handled = true;
        }
    }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        if (!IsInThisWindow(e.OriginalSource))
        {
            return;
        }

        if (!Topmost)
        {
            WidgetWindowNative.BringForward(_handle);
        }

        var canDrag = !IsOnButton(e.OriginalSource as DependencyObject);
        _interaction.Press(e.GetPosition(this), canDrag);
        if (canDrag)
        {
            // Otherwise a release outside the window would go unnoticed.
            _ = Mouse.Capture(this, CaptureMode.SubTree);
        }
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (!_interaction.IsActive)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            FinishInteraction();
        }
        else
        {
            HandlePointer(e.GetPosition(this));
        }
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (ReferenceEquals(e.OriginalSource, this))
        {
            FinishInteraction();
        }
    }

    protected override void OnMouseDoubleClick(MouseButtonEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.ChangedButton == MouseButton.Left
            && IsInThisWindow(e.OriginalSource)
            && !IsOnButton(e.OriginalSource as DependencyObject))
        {
            FinishInteraction();
            _context.Actions.OpenSettings();
            e.Handled = true;
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!IsInThisWindow(e.OriginalSource))
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Escape:
                RequestHide();
                e.Handled = true;
                break;
            case Key.F2:
                _context.Actions.OpenSettings();
                e.Handled = true;
                break;
            default:
                e.Handled = _view.HandlePageKey(e.Key);
                break;
        }
    }

    private void OnSettingsMenuClick(object sender, RoutedEventArgs e) => _context.Actions.OpenSettings();

    private void OnHideMenuClick(object sender, RoutedEventArgs e) => RequestHide();

    // The menu of a window that is not active gets no word about clicks elsewhere.
    private void OnMenuOpened(object sender, RoutedEventArgs e)
    {
        var menu = (ContextMenu)sender;
        StopWatchingMenu();
        _menuWatcher = new OutsideClickWatcher(
            (x, y) => IsOnMenu(menu, new WpfPoint(x, y)),
            () => menu.IsOpen = false);
    }

    private void OnMenuClosed(object sender, RoutedEventArgs e) => StopWatchingMenu();

    private void StopWatchingMenu()
    {
        _menuWatcher?.Dispose();
        _menuWatcher = null;
    }

    private static bool IsOnMenu(ContextMenu menu, WpfPoint screenPosition) =>
        PresentationSource.FromVisual(menu) is not null
        && new Rect(menu.RenderSize).Contains(menu.PointFromScreen(screenPosition));

    /// <summary>Events of a popup also pass through the window that owns it.</summary>
    private bool IsInThisWindow(object source) =>
        source is DependencyObject element
        && PresentationSource.FromDependencyObject(element) is HwndSource { Handle: var handle }
        && handle == _handle;

    private static bool IsOnButton(DependencyObject? element)
    {
        while (element is not null and not System.Windows.Controls.Primitives.ButtonBase)
        {
            element = element is Visual or Media3DVisual
                ? VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);
        }

        return element is not null;
    }
}

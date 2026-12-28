using System.Windows;
using System.Windows.Interop;
using ClaudeUsage.Windows.Controls.Companions;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// Tells whether an element can really be seen: it is in an open window that is not minimised or on
/// another virtual desktop, no ancestor is hidden, and the screen is on and unlocked. Countdowns,
/// spinners and companions work only while it is active.
/// </summary>
/// <remarks>
/// It starts inactive and reports changes only. Windows does not tell a window that others cover it
/// completely, so that case counts as visible.
/// </remarks>
internal sealed class SurfaceActivity
{
    private readonly FrameworkElement _element;
    private readonly Action<bool> _changed;
    private readonly ScreenState? _screenOverride;
    private ScreenState? _screen;
    private Window? _window;

    /// <param name="screen">Defaults to the real screen.</param>
    public SurfaceActivity(FrameworkElement element, Action<bool> changed, ScreenState? screen = null)
    {
        _element = element ?? throw new ArgumentNullException(nameof(element));
        _changed = changed ?? throw new ArgumentNullException(nameof(changed));
        _screenOverride = screen;
        element.Loaded += (_, _) => Attach();
        element.Unloaded += (_, _) => Detach();
        element.IsVisibleChanged += (_, _) => Update();
        if (element.IsLoaded)
        {
            Attach();
        }
    }

    public bool IsActive { get; private set; }

    private void Attach()
    {
        Release();
        _screen = _screenOverride ?? ScreenState.Current;
        _screen.Changed += OnScreenChanged;
        _window = Window.GetWindow(_element);
        if (_window is not null)
        {
            _window.StateChanged += OnWindowStateChanged;
        }

        Update();
    }

    private void Detach()
    {
        Release();
        Update();
    }

    // The screen outlives every window, so an element must not stay subscribed.
    private void Release()
    {
        if (_screen is not null)
        {
            _screen.Changed -= OnScreenChanged;
            _screen = null;
        }

        if (_window is not null)
        {
            _window.StateChanged -= OnWindowStateChanged;
            _window = null;
        }
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => Update();

    private void OnScreenChanged(object? sender, EventArgs e)
    {
        if (_element.CheckAccess())
        {
            Update();
        }
        else
        {
            _ = _element.Dispatcher.BeginInvoke(Update);
        }
    }

    private void Update()
    {
        var isActive = CanBeSeen();
        if (isActive == IsActive)
        {
            return;
        }

        IsActive = isActive;
        _changed(isActive);
    }

    private bool CanBeSeen() =>
        _screen is { IsViewable: true } screen
        && _element.IsVisible
        && _window?.WindowState != WindowState.Minimized
        && PresentationSource.FromVisual(_element) is HwndSource source
        && !screen.IsCloaked(source.Handle);
}

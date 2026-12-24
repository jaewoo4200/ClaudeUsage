using System.ComponentModel;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Services;

public enum WidgetWindowMode
{
    /// <summary>Shown while the setting is on. Positions are saved.</summary>
    Normal,

    /// <summary>Always shown, and nothing is saved.</summary>
    Diagnostic,

    /// <summary>
    /// Like <see cref="Diagnostic"/>, as normal windows with a title and a taskbar button. Hiding
    /// one ends the app.
    /// </summary>
    Standalone,
}

/// <summary>
/// Owns the widget windows and keeps them equal to the settings: which are open, in which layout
/// and at which place. A window that is not wanted is closed, so nothing in it keeps running. UI
/// thread only.
/// </summary>
public sealed class WidgetWindowHost
{
    private readonly SurfaceContext _context;
    private readonly WidgetWindowMode _mode;
    private readonly Dictionary<WidgetPanelKind, FloatingWidgetWindow> _windows = [];
    private readonly HashSet<WidgetPanelKind> _hidden = [];
    private bool _isStarted;
    private bool _isApplying;

    public WidgetWindowHost(SurfaceContext context, WidgetWindowMode mode = WidgetWindowMode.Normal)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _mode = mode;
        _context.Settings.PropertyChanged += OnSettingChanged;
    }

    /// <summary>Raised for a new window before it is shown.</summary>
    internal event EventHandler<FloatingWidgetWindow>? WindowCreated;

    /// <summary>The open windows in the order Combined, Claude, Codex, Gemini.</summary>
    public IReadOnlyList<FloatingWidgetWindow> VisibleWindows =>
        [.. _windows.OrderBy(entry => entry.Key).Select(entry => entry.Value).Where(window => window.IsVisible)];

    /// <summary>Shows what the settings ask for, and follows them from now on.</summary>
    public void Start()
    {
        _isStarted = true;
        Apply();
    }

    /// <summary>Creates the windows the settings ask for without showing them.</summary>
    public IReadOnlyList<FloatingWidgetWindow> CreateWanted()
    {
        var wanted = WantedKinds();
        for (var slot = 0; slot < wanted.Count; slot++)
        {
            CreateMissing(wanted[slot], new WidgetWindowSlot(slot, wanted.Count));
        }

        return [.. wanted.Select(kind => _windows[kind])];
    }

    /// <summary>
    /// Hides one window until widgets are shown again. When it was the last one, widgets are off.
    /// Which services are visible does not change.
    /// </summary>
    public void Hide(WidgetPanelKind kind)
    {
        _hidden.Add(kind);
        Close(kind);
        RememberVisibility();
    }

    public void CloseForExit()
    {
        _isStarted = false;
        _context.Settings.PropertyChanged -= OnSettingChanged;
        foreach (var kind in _windows.Keys.ToArray())
        {
            Close(kind);
        }
    }

    private IReadOnlyList<WidgetPanelKind> WantedKinds() =>
        _mode == WidgetWindowMode.Normal && !_context.Settings.FloatingWidgetVisible
            ? []
            : [.. WidgetWindowPlanner.Kinds(_context.Settings).Where(kind => !_hidden.Contains(kind))];

    private void Apply()
    {
        if (!_isStarted || _isApplying)
        {
            return;
        }

        _isApplying = true;
        try
        {
            var wanted = CreateWanted();
            foreach (var kind in _windows.Where(entry => !wanted.Contains(entry.Value)).Select(entry => entry.Key).ToArray())
            {
                Close(kind);
            }

            foreach (var window in wanted)
            {
                window.ShowInFront();
            }

            RememberVisibility();
        }
        finally
        {
            _isApplying = false;
        }
    }

    private void CreateMissing(WidgetPanelKind kind, WidgetWindowSlot slot)
    {
        if (!_windows.ContainsKey(kind))
        {
            var window = new FloatingWidgetWindow(_context, kind, _mode, slot);
            _windows[kind] = window;
            WindowCreated?.Invoke(this, window);
        }
    }

    private void Close(WidgetPanelKind kind)
    {
        if (_windows.Remove(kind, out var window))
        {
            window.CloseByHost();
        }
    }

    private void RememberVisibility()
    {
        if (_mode == WidgetWindowMode.Normal)
        {
            _context.Settings.FloatingWidgetVisible = _windows.Count > 0;
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.FloatingWidgetVisible):
                // Switching widgets on or off as a whole forgets which ones were hidden one by one.
                _hidden.Clear();
                Apply();
                break;
            case nameof(AppSettings.WidgetLayout):
            case nameof(AppSettings.VisibleProviders):
            case nameof(AppSettings.SeparateClaudeWidgetEnabled):
            case nameof(AppSettings.SeparateCodexWidgetEnabled):
            case nameof(AppSettings.SeparateGeminiWidgetEnabled):
                Apply();
                break;
        }
    }
}

using System.ComponentModel;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Whether one widget shows the weekly mix. Hovering opens it until the pointer leaves the widget,
/// the pin keeps it open in every widget.
/// </summary>
internal sealed class WidgetBreakdownPresentation : IDisposable
{
    private readonly AppSettings _settings;
    private bool _isRevealed;

    // After the user closed the mix, hovering does not open it again until the pointer left.
    private bool _isHoverSuppressed;

    public WidgetBreakdownPresentation(AppSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _settings.PropertyChanged += OnSettingChanged;
    }

    /// <summary>Raised after <see cref="IsOpen"/> or <see cref="IsPinned"/> may have changed.</summary>
    public event EventHandler? Changed;

    public bool IsPinned => _settings.WidgetBreakdownPinned;

    public bool IsOpen => IsPinned || _isRevealed;

    /// <summary>The pointer entered the weekly row or the mix itself.</summary>
    public void Reveal()
    {
        if (!_isHoverSuppressed)
        {
            SetRevealed(true);
        }
    }

    /// <summary>What a press on the title or on the pie button of the weekly row does.</summary>
    public void Toggle()
    {
        if (IsOpen)
        {
            _settings.WidgetBreakdownPinned = false;
            Dismiss();
        }
        else
        {
            Show();
        }
    }

    public void TogglePin()
    {
        _settings.WidgetBreakdownPinned = !_settings.WidgetBreakdownPinned;
        Dismiss();
    }

    public void ResetForLayoutChange() => Close(suppressHover: false);

    /// <summary>The pointer has been away from the whole widget for a moment.</summary>
    public void DismissAfterExit() => Close(suppressHover: false);

    public void Dispose() => _settings.PropertyChanged -= OnSettingChanged;

    internal void Show()
    {
        _isHoverSuppressed = false;
        SetRevealed(true);
    }

    internal void Dismiss() => Close(suppressHover: true);

    private void Close(bool suppressHover)
    {
        _isHoverSuppressed = suppressHover;
        SetRevealed(false);
    }

    private void SetRevealed(bool isRevealed)
    {
        if (_isRevealed != isRevealed)
        {
            _isRevealed = isRevealed;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.WidgetBreakdownPinned))
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}

using WpfPoint = System.Windows.Point;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Follows one press of the left button on a widget, from the press to its release. Meanwhile the widget keeps its size, and hovering changes nothing.
/// </summary>
internal sealed class WidgetInteraction
{
    /// <summary>A shorter movement is still a click.</summary>
    public const double DragThreshold = 3;

    private WpfPoint? _press;
    private bool _canDrag;

    /// <summary>Raised after <see cref="IsActive"/> became false.</summary>
    public event EventHandler? Finished;

    public bool IsActive => _press is not null;

    public bool IsDragging { get; private set; }

    /// <summary>Where the widget is held, in device independent pixels of its window.</summary>
    public WpfPoint GrabPoint => _press ?? default;

    /// <param name="position">In device independent pixels of the window.</param>
    /// <param name="canDrag">False for a press on a button.</param>
    public void Press(WpfPoint position, bool canDrag)
    {
        _press = position;
        _canDrag = canDrag;
        IsDragging = false;
    }

    /// <returns>True once per press, when the pointer went far enough.</returns>
    public bool TryStartDrag(WpfPoint position)
    {
        if (_press is not { } press || !_canDrag || IsDragging || (position - press).Length < DragThreshold)
        {
            return false;
        }

        IsDragging = true;
        return true;
    }

    /// <summary>Safe to call more than once, because several events can end the same press.</summary>
    /// <returns>Whether the widget was dragged.</returns>
    public bool Finish()
    {
        if (!IsActive)
        {
            return false;
        }

        var wasDragging = IsDragging;
        _press = null;
        IsDragging = false;
        Finished?.Invoke(this, EventArgs.Empty);
        return wasDragging;
    }
}

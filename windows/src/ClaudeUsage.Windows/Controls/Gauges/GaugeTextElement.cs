using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using MediaColor = System.Windows.Media.Color;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// A line of gauge text whose capitals are centred in the element. It may draw past its slot, as
/// a fixed-size text does on macOS, instead of being cut.
/// </summary>
internal sealed class GaugeTextElement : FrameworkElement
{
    private GaugeText? _text;
    private string _accessibleText = string.Empty;
    private MediaColor _color;
    private bool _fades = true;

    public GaugeTextElement()
    {
        IsHitTestVisible = false;
        Focusable = false;
    }

    /// <summary>Right-aligned text ends at the right edge of the element.</summary>
    public bool IsRightAligned { get; init; }

    public void Show(GaugeText text, string accessibleText, MediaColor color, bool fades = true)
    {
        var needsLayout = _text is null || !_text.Width.Equals(text.Width) || !_text.CapHeight.Equals(text.CapHeight);
        _text = text;
        _accessibleText = accessibleText;
        _color = color;
        _fades = fades;
        if (needsLayout)
        {
            InvalidateMeasure();
        }

        InvalidateVisual();
    }

    protected override WpfSize MeasureOverride(WpfSize availableSize) => _text is null
        ? default
        : new WpfSize(Math.Min(_text.Width, availableSize.Width), Math.Min(_text.CapHeight, availableSize.Height));

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (_text is null)
        {
            return;
        }

        var x = IsRightAligned ? ActualWidth - _text.Width : 0;
        _text.Draw(drawingContext, x, ActualHeight / 2, _color, _fades);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new TextPeer(this);

    private sealed class TextPeer(GaugeTextElement owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(GaugeTextElement);

        protected override string GetNameCore() => ((GaugeTextElement)Owner)._accessibleText;
    }
}

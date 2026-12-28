using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Effects;
using ClaudeUsage.Windows.Design;
using MediaPen = System.Windows.Media.Pen;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>What every gauge shows. The parts of the weekly mix replace the level colour.</summary>
public sealed record GaugeReading(
    double Utilization,
    string TimerText = "",
    IReadOnlyList<GaugeSegment>? Segments = null)
{
    public static GaugeReading Empty { get; } = new(0);

    public UsageLevel Level => UsageLevels.Of(Utilization);

    /// <summary>The filled share from 0 to 1. The text next to it is not clamped.</summary>
    public double Fraction => Math.Clamp(Utilization / 100, 0, 1);

    public bool HasSegments => Segments is { Count: > 0 };

    /// <summary>True when only the remaining time differs, so the glow can stay as it is.</summary>
    internal bool HasSameFill(GaugeReading other) =>
        Utilization.Equals(other.Utilization)
        && (ReferenceEquals(Segments, other.Segments)
            || (Segments is { } mine && other.Segments is { } theirs && mine.SequenceEqual(theirs)));
}

/// <summary>
/// Base of the drawn gauges: a soft glow in its own cached layer below the sharp parts. macOS does
/// not animate gauges, so new values appear at once.
/// </summary>
public abstract class GaugeElement : FrameworkElement
{
    /// <summary>
    /// SwiftUI blur radii are standard deviations; a WPF <see cref="BlurEffect"/> radius is three.
    /// </summary>
    internal const double BlurScale = 3;

    public static readonly DependencyProperty ReadingProperty = DependencyProperty.Register(
        nameof(Reading),
        typeof(GaugeReading),
        typeof(GaugeElement),
        new FrameworkPropertyMetadata(GaugeReading.Empty, OnReadingChanged));

    private readonly VisualCollection _layers;
    private bool _isGlowStale = true;

    protected GaugeElement()
    {
        _layers = new VisualCollection(this);
        IsHitTestVisible = false;
        Focusable = false;
        RenderOptions.SetEdgeMode(this, EdgeMode.Unspecified);
    }

    public GaugeReading Reading
    {
        get => (GaugeReading)GetValue(ReadingProperty);
        set => SetValue(ReadingProperty, value);
    }

    protected DesignTokens Tokens => DesignScope.GetTokens(this);

    protected override int VisualChildrenCount => _layers.Count;

    /// <summary>The text assistive technology reads for this gauge.</summary>
    protected virtual string AccessibleText => ViewModels.UsageStore.RoundedPercent(Reading.Utilization) + "%";

    protected override Visual GetVisualChild(int index) => _layers[index];

    protected DrawingVisual AddLayer()
    {
        var layer = new DrawingVisual();
        _layers.Add(layer);
        return layer;
    }

    /// <summary>A blurred layer that is re-rendered only when its content changes.</summary>
    protected DrawingVisual AddBlurredLayer(ContainerVisual? parent = null)
    {
        var layer = new DrawingVisual();
        if (parent is not null)
        {
            parent.Children.Add(layer);
            return layer;
        }

        var cache = new ContainerVisual { CacheMode = new BitmapCache() };
        cache.Children.Add(layer);
        _layers.Add(cache);
        return layer;
    }

    protected static void SetBlur(DrawingVisual layer, double standardDeviation, double opacity)
    {
        var effect = new BlurEffect
        {
            Radius = standardDeviation * BlurScale,
            KernelType = KernelType.Gaussian,
            RenderingBias = RenderingBias.Quality,
        };
        effect.Freeze();
        layer.Effect = effect;
        layer.Opacity = opacity;
    }

    protected static void Clear(DrawingVisual layer)
    {
        layer.Effect = null;
        layer.RenderOpen().Close();
    }

    protected static MediaPen HighContrastOutline(DesignTokens tokens)
    {
        var pen = new MediaPen(tokens.TextPrimary.ToBrush(), 1);
        pen.Freeze();
        return pen;
    }

    /// <summary>Draws the layers that do not depend on the remaining time.</summary>
    protected abstract void DrawGlow(DesignTokens tokens, GaugeReading reading, WpfSize size);

    /// <summary>Draws the sharp parts. Called again for every countdown tick.</summary>
    protected abstract void DrawSharp(DesignTokens tokens, GaugeReading reading, WpfSize size);

    protected sealed override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        _isGlowStale = true;
        Redraw();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        _isGlowStale = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new GaugeAutomationPeer(this);

    private static void OnReadingChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        var gauge = (GaugeElement)target;
        var previous = (GaugeReading)e.OldValue;
        gauge._isGlowStale |= !gauge.Reading.HasSameFill(previous);
        gauge.Redraw();
        if (UIElementAutomationPeer.FromElement(gauge) is { } peer)
        {
            peer.InvalidatePeer();
        }
    }

    private void Redraw()
    {
        if (RenderSize.Width <= 0 || RenderSize.Height <= 0)
        {
            return;
        }

        var tokens = Tokens;
        if (_isGlowStale)
        {
            DrawGlow(tokens, Reading, RenderSize);
            _isGlowStale = false;
        }

        DrawSharp(tokens, Reading, RenderSize);
    }

    private sealed class GaugeAutomationPeer(GaugeElement owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => Owner.GetType().Name;

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetNameCore()
        {
            var name = AutomationProperties.GetName(Owner);
            return string.IsNullOrEmpty(name) ? ((GaugeElement)Owner).AccessibleText : name;
        }
    }
}

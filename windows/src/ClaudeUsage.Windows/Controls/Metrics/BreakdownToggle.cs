using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using ClaudeUsage.Windows.Accessibility;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using MediaBrushes = System.Windows.Media.Brushes;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>
/// The outlined "Mix" button on the Claude 7-day row of the flyout. Checked keeps the mix open
/// after the pointer leaves.
/// </summary>
internal sealed class BreakdownToggle : ToggleButton
{
    private const double ButtonRadius = 5;
    private const double ChevronRatio = 0.68;
    private const double RingReach = 3;
    private const double RingThickness = 1.5;

    private readonly DesignTokens _tokens;
    private readonly double _fontSize;
    private readonly string _text;
    private bool _isOpen;
    private bool _isPinned;

    public BreakdownToggle(DesignTokens tokens, AppLanguage language)
    {
        // The label line of the bar themes is only 14 high, so their button is a little flatter.
        var isTall = tokens.Theme is ThemeKind.Daangn or ThemeKind.Donut;
        _tokens = tokens;
        _fontSize = isTall ? 10.5 : 10;
        _text = L10n.T("breakdown_toggle", language);
        Template = BareTemplate(typeof(ToggleButton), RingReach);
        FocusVisualStyle = null;
        Cursor = System.Windows.Input.Cursors.Arrow;
        VerticalAlignment = VerticalAlignment.Center;
        LabelPadding = new Thickness(5, isTall ? 2 : 1, 5, isTall ? 2 : 1);
        ToolTip = L10n.T("breakdown_toggle_help", language);
        AutomationProperties.SetName(this, L10n.T("breakdown_toggle_help", language));
        AutomationProperties.SetAutomationId(this, "breakdown-toggle");
        Checked += OnCheckedChanged;
        Unchecked += OnCheckedChanged;
        Redraw();
    }

    /// <summary>The user pinned or unpinned the mix, by pointer, keyboard or assistive technology.</summary>
    public event EventHandler<bool>? PinnedChanged;

    private Thickness LabelPadding { get; }

    /// <summary>Turns the chevron up while the mix is visible, also when only hovering.</summary>
    public void Show(bool isOpen, bool isPinned)
    {
        if (_isOpen == isOpen && _isPinned == isPinned)
        {
            return;
        }

        _isOpen = isOpen;
        _isPinned = isPinned;
        IsChecked = isPinned;
        Redraw();
    }

    /// <summary>
    /// A template without any Windows button chrome: the content and, for the keyboard, a ring around
    /// it. Use it with an empty <c>FocusVisualStyle</c>.
    /// </summary>
    /// <param name="ringReach">How far the ring lies outside of the control.</param>
    internal static ControlTemplate BareTemplate(Type targetType, double ringReach)
    {
        var ring = new FrameworkElementFactory(typeof(Border), "FocusRing");
        ring.SetValue(MarginProperty, new Thickness(-ringReach));
        ring.SetValue(Border.BorderThicknessProperty, new Thickness(RingThickness));
        ring.SetValue(Border.CornerRadiusProperty, new CornerRadius(ButtonRadius + ringReach - (RingThickness / 2)));
        ring.SetValue(IsHitTestVisibleProperty, false);
        var host = new FrameworkElementFactory(typeof(Grid));
        host.SetValue(System.Windows.Controls.Panel.BackgroundProperty, MediaBrushes.Transparent);
        host.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        host.AppendChild(ring);
        var focused = new Trigger { Property = KeyboardFocusRing.IsShownProperty, Value = true };
        // The accent of some themes is too pale on their cards.
        focused.Setters.Add(new Setter(
            Border.BorderBrushProperty, new DynamicResourceExtension("PrimaryTextBrush"), "FocusRing"));
        var template = new ControlTemplate(targetType) { VisualTree = host, Triggers = { focused } };
        template.Seal();
        return template;
    }

    private void OnCheckedChanged(object sender, RoutedEventArgs e)
    {
        var isPinned = IsChecked == true;
        if (isPinned != _isPinned)
        {
            PinnedChanged?.Invoke(this, isPinned);
        }
    }

    private void Redraw()
    {
        var ink = _isPinned ? _tokens.Background : _tokens.TextSecondary;
        var label = UiText.Create(_fontSize, FontWeights.SemiBold, ink, _text);
        if (_fontSize <= 10)
        {
            label.LineHeight = 12;
        }

        var chevron = GaugeGlyphs.Chevron(_fontSize * ChevronRatio, ink, _isOpen);
        chevron.Margin = new Thickness(2, 0, 0, 0);
        Content = new Border
        {
            Padding = LabelPadding,
            CornerRadius = new CornerRadius(ButtonRadius),
            Background = _isPinned ? _tokens.TextPrimary.ToBrush() : MediaBrushes.Transparent,
            Child = new StackPanel
            {
                Orientation = System.Windows.Controls.Orientation.Horizontal,
                Children = { label, chevron },
            },
        };
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var color = _isPinned ? _tokens.TextPrimary : _tokens.TextTertiary;
        var pen = new System.Windows.Media.Pen(color.ToBrush(), 1);
        drawingContext.DrawRoundedRectangle(null, pen, new Rect(RenderSize), ButtonRadius, ButtonRadius);
    }
}

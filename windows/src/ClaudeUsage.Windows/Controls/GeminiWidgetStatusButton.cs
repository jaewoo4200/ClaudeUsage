using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using Button = System.Windows.Controls.Button;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using WpfPoint = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// The 16 x 16 Gemini state mark in a widget header. A click opens or closes the connection
/// details below it. It keeps its size in every state, and a press on it never drags the widget
/// or gives it the keyboard focus.
/// </summary>
public sealed class GeminiWidgetStatusButton : Button
{
    private const double ButtonSize = 16;
    private const double DotSize = 5;
    private const double GlyphSize = 11;
    private const double DetailsWidth = 280;

    // Room for the shadow of the details inside their popup.
    private const double ShadowMargin = 14;
    private const double DetailsGap = 4;

    private readonly GeminiStatusContext _context;
    private readonly ConnectionGlyph _glyph = new()
    {
        HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
    };

    private readonly Popup _popup;
    private OutsideClickWatcher? _outsideClicks;

    public GeminiWidgetStatusButton(GeminiStatusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        Width = ButtonSize;
        Height = ButtonSize;
        VerticalAlignment = VerticalAlignment.Center;
        FocusVisualStyle = null;
        Template = CreateTemplate();
        Content = _glyph;
        AutomationProperties.SetAutomationId(this, "gemini-widget-status");
        _popup = new Popup
        {
            AllowsTransparency = true,
            HorizontalOffset = (ButtonSize - DetailsWidth) / 2 - ShadowMargin,
            Placement = PlacementMode.Bottom,
            PlacementTarget = this,
            PopupAnimation = PopupAnimation.None,
            StaysOpen = true,
            VerticalOffset = DetailsGap - ShadowMargin,
        };
        _popup.Opened += (_, _) => WatchOutside();
        _popup.Closed += (_, _) => StopWatching();
        Unloaded += (_, _) => CloseDetails();
        IsVisibleChanged += (_, _) => CloseDetails();
        WeakEventManager<UsageStore, EventArgs>.AddHandler(
            context.Store, nameof(UsageStore.Changed), OnStoreChanged);
        Refresh();
    }

    /// <summary>True while the connection details are shown.</summary>
    public bool IsOpen => _popup.IsOpen;

    internal ConnectionGlyphKind Glyph => _glyph.Kind;

    internal GeminiConnectionDetails? Details => (_popup.Child as Border)?.Child as GeminiConnectionDetails;

    public void CloseDetails() => _popup.IsOpen = false;

    protected override void OnClick()
    {
        base.OnClick();
        if (_popup.IsOpen)
        {
            CloseDetails();
            return;
        }

        _popup.Child ??= new Border
        {
            Padding = new Thickness(ShadowMargin),
            Child = new GeminiConnectionDetails(_context, CloseDetails),
        };
        _popup.IsOpen = true;
    }

    /// <summary>
    /// Presses the button without focusing it, because taking the focus would activate the widget.
    /// The event ends here, so the widget does not start to move.
    /// </summary>
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        e.Handled = true;
        if (CaptureMouse())
        {
            IsPressed = true;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.Escape && _popup.IsOpen)
        {
            CloseDetails();
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var store = _context.Store;
        var isLoaded = store.Gemini.IsLoaded;
        var help = store.GeminiStatusHelp;
        _glyph.Kind = GeminiStatusContent.ButtonGlyph(store.Gemini.Status);
        _glyph.Size = isLoaded ? DotSize : GlyphSize;
        _glyph.SetResourceReference(
            ConnectionGlyph.ForegroundProperty, isLoaded ? "SuccessBrush" : "SecondaryTextBrush");
        ToolTip = help;
        AutomationProperties.SetName(this, L10n.T("gemini_connection_status", store.Settings.Language));
        AutomationProperties.SetHelpText(this, help);
    }

    private void WatchOutside()
    {
        _outsideClicks?.Dispose();
        _outsideClicks = new OutsideClickWatcher(IsOnButtonOrDetails, CloseDetails);
        if (System.Windows.Application.Current is { } application)
        {
            application.Deactivated += OnApplicationDeactivated;
        }
    }

    private void StopWatching()
    {
        _outsideClicks?.Dispose();
        _outsideClicks = null;
        if (System.Windows.Application.Current is { } application)
        {
            application.Deactivated -= OnApplicationDeactivated;
        }
    }

    private void OnApplicationDeactivated(object? sender, EventArgs e) =>
        _ = Dispatcher.BeginInvoke(CloseDetails, DispatcherPriority.Normal);

    /// <summary>A press on the button itself is not outside, because its click closes the details.</summary>
    private bool IsOnButtonOrDetails(int x, int y)
    {
        var position = new WpfPoint(x, y);
        return IsOn(this, position) || (Details is { } details && IsOn(details, position));
    }

    private static bool IsOn(FrameworkElement element, WpfPoint screenPosition) =>
        PresentationSource.FromVisual(element) is not null
        && new Rect(element.RenderSize).Contains(element.PointFromScreen(screenPosition));

    /// <summary>The whole square answers the mouse, not only the lines of the mark.</summary>
    private static ControlTemplate CreateTemplate()
    {
        var face = new FrameworkElementFactory(typeof(Border), "Face");
        face.SetValue(Border.BackgroundProperty, System.Windows.Media.Brushes.Transparent);
        face.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
        face.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        face.SetValue(Border.BorderBrushProperty, System.Windows.Media.Brushes.Transparent);
        face.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        var focused = new Trigger { Property = IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(
            Border.BorderBrushProperty, new DynamicResourceExtension("AccentBrush"), "Face"));
        return new ControlTemplate(typeof(GeminiWidgetStatusButton))
        {
            VisualTree = face,
            Triggers = { focused },
        };
    }
}

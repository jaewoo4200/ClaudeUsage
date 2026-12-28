using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;
using WpfPoint = System.Windows.Point;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// The floating panel around <see cref="TodayTokensView"/>. It is centred below its target, or
/// above it when there is no room, and closes on Escape and on a press anywhere else.
/// </summary>
internal sealed partial class TodayTokensPopup : Popup
{
    private const double ShadowSize = 14;
    private const double TargetGap = 4;
    private const double BorderSize = 1;

    /// <summary>Transparent space that keeps the shadow inside the popup's own window.</summary>
    public static readonly Thickness ShadowMargin = new(ShadowSize);

    private readonly ForeignPressWatcher _foreignPress;

    static TodayTokensPopup() => IsOpenProperty.OverrideMetadata(
        typeof(TodayTokensPopup),
        new FrameworkPropertyMetadata(false, (popup, e) =>
            ((TodayTokensPopup)popup).OnIsOpenChanged((bool)e.NewValue)));

    public TodayTokensPopup(FrameworkElement target)
    {
        InitializeComponent();
        PlacementTarget = target;
        CustomPopupPlacementCallback = Place;
        _foreignPress = new ForeignPressWatcher(Close);
    }

    /// <summary>
    /// Raised at once, while <see cref="Popup.Closed"/> waits until the window is destroyed.
    /// </summary>
    public event EventHandler? IsOpenChanged;

    public TodayTokensView View => Details;

    public void Open()
    {
        Details.MaxHeight = AvailableHeight((FrameworkElement)PlacementTarget);
        Details.ScrollToTop();
        IsOpen = true;
    }

    public void Close() => IsOpen = false;

    /// <summary>
    /// Input in this window stays here. By default it would bubble on to the target and its
    /// window: a press would press the button, a double-click or drag would act on the widget.
    /// </summary>
    protected override DependencyObject? GetUIParentCore() => null;

    private void OnIsOpenChanged(bool isOpen)
    {
        if (isOpen)
        {
            InputManager.Current.PreProcessInput += OnPreProcessInput;
            _foreignPress.Start();
        }
        else
        {
            InputManager.Current.PreProcessInput -= OnPreProcessInput;
            _foreignPress.Stop();
        }

        IsOpenChanged?.Invoke(this, EventArgs.Empty);
    }

    // The host windows hide on Escape in their own preview handlers, so the key has to be taken
    // before it is routed at all.
    private void OnPreProcessInput(object sender, PreProcessInputEventArgs e)
    {
        if (e.StagingItem.Input is System.Windows.Input.KeyEventArgs { Key: Key.Escape } key
            && key.RoutedEvent == Keyboard.PreviewKeyDownEvent)
        {
            e.Cancel();
            Close();
        }
    }

    // Sizes and offsets are in screen pixels here.
    private CustomPopupPlacement[] Place(WpfSize popupSize, WpfSize targetSize, WpfPoint offset)
    {
        var scale = VisualTreeHelper.GetDpi(PlacementTarget).DpiScaleY;
        var overlap = (ShadowSize - TargetGap) * scale;
        var left = (targetSize.Width - popupSize.Width) / 2;
        return
        [
            new(new WpfPoint(left, targetSize.Height - overlap), PopupPrimaryAxis.Horizontal),
            new(new WpfPoint(left, overlap - popupSize.Height), PopupPrimaryAxis.Horizontal),
        ];
    }

    private static double AvailableHeight(FrameworkElement target)
    {
        var center = target.PointToScreen(new WpfPoint(target.ActualWidth / 2, target.ActualHeight / 2));
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)center.X, (int)center.Y));
        var height = screen.WorkingArea.Height / VisualTreeHelper.GetDpi(target).DpiScaleY;
        return Math.Max(0, height - 2 * (ShadowSize + BorderSize));
    }
}

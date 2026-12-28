using System.Collections;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// Opens and closes the token details in a floating panel. It is a plain button: give it any
/// content (a sum icon by default) and any button style. Set <see cref="Store"/> and
/// <see cref="Actions"/>. The panel is not scaled with the button and takes no input away from
/// the host; it closes by itself when the button is hidden or removed.
/// </summary>
public sealed class TodayTokensButton : System.Windows.Controls.Button
{
    /// <summary>The press that closes the panel reaches the button right after the panel closed.</summary>
    private const long SamePressMilliseconds = 100;
    private const double DefaultIconSize = 12;

    public static readonly DependencyProperty StoreProperty = DependencyProperty.Register(
        nameof(Store),
        typeof(UsageStore),
        typeof(TodayTokensButton),
        new PropertyMetadata(null, OnSourceChanged));

    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions),
        typeof(IAppActions),
        typeof(TodayTokensButton),
        new PropertyMetadata(null, OnSourceChanged));

    private static readonly DependencyPropertyKey IsOpenPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsOpen),
        typeof(bool),
        typeof(TodayTokensButton),
        new PropertyMetadata(false, (owner, _) =>
            ((TodayTokensButton)owner).IsOpenChanged?.Invoke(owner, EventArgs.Empty)));

    public static readonly DependencyProperty IsOpenProperty = IsOpenPropertyKey.DependencyProperty;

    private TodayTokensPopup? _popup;
    private long? _closedAt;
    private bool _isClosingPress;

    public TodayTokensButton()
    {
        AutomationProperties.SetAutomationId(this, "today-token-details-button");
        SetResourceReference(AutomationProperties.NameProperty, L10n.ResourcePrefix + "today_tokens_details");
        SetResourceReference(ToolTipProperty, L10n.ResourcePrefix + "today_tokens_details");
        Content = CreateDefaultIcon();
        IsVisibleChanged += (_, _) => CloseWhenHidden();
        Unloaded += (_, _) => ClosePopup();
    }

    /// <summary>Raised after <see cref="IsOpen"/> changed, for hosts that stay up meanwhile.</summary>
    public event EventHandler? IsOpenChanged;

    public UsageStore? Store
    {
        get => (UsageStore?)GetValue(StoreProperty);
        set => SetValue(StoreProperty, value);
    }

    /// <summary>Opens the price pages. Without it the links are disabled.</summary>
    public IAppActions? Actions
    {
        get => (IAppActions?)GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    public bool IsOpen => (bool)GetValue(IsOpenProperty);

    internal TodayTokensPopup? Popup => _popup;

    public void OpenPopup()
    {
        if (IsOpen || !IsVisible || PresentationSource.FromVisual(this) is null)
        {
            return;
        }

        var popup = _popup ??= CreatePopup();
        popup.Open();
    }

    public void ClosePopup() => _popup?.Close();

    protected override IEnumerator LogicalChildren => _popup is null
        ? base.LogicalChildren
        : WithPopup(base.LogicalChildren, _popup);

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _isClosingPress = Environment.TickCount64 - _closedAt < SamePressMilliseconds;
        base.OnPreviewMouseLeftButtonDown(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _isClosingPress = false;
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (IsOpen)
        {
            ClosePopup();
            return;
        }

        if (_isClosingPress)
        {
            return;
        }

        var isKeyboardUsed = InputManager.Current.MostRecentInputDevice is KeyboardDevice;
        OpenPopup();
        if (isKeyboardUsed && IsOpen)
        {
            _popup?.View.FocusContent();
        }
    }

    private static void OnSourceChanged(DependencyObject owner, DependencyPropertyChangedEventArgs e) =>
        ((TodayTokensButton)owner).UpdateView();

    private static IEnumerator WithPopup(IEnumerator children, TodayTokensPopup popup)
    {
        while (children.MoveNext())
        {
            yield return children.Current;
        }

        yield return popup;
    }

    private TodayTokensPopup CreatePopup()
    {
        var popup = new TodayTokensPopup(this);
        popup.IsOpenChanged += (_, _) => OnPopupChanged(popup);
        popup.View.AddHandler(
            TodayTokenCostSection.LinkOpeningEvent,
            new RoutedEventHandler((_, _) => ClosePopup()));

        // A logical child finds the host's resources. As a visual child it would also be scaled
        // by a Viewbox around the button.
        AddLogicalChild(popup);
        _popup = popup;
        UpdateView();
        return popup;
    }

    private void UpdateView()
    {
        if (_popup is { } popup)
        {
            popup.View.Store = Store;
            popup.View.Actions = Actions;
        }
    }

    private void OnPopupChanged(TodayTokensPopup popup)
    {
        var isOpen = popup.IsOpen;
        _closedAt = isOpen ? null : Environment.TickCount64;
        ToolTipService.SetIsEnabled(this, !isOpen);

        // Otherwise the keyboard would stay on an element of the closed panel.
        if (!isOpen && popup.View.IsKeyboardFocusWithin)
        {
            Focus();
        }

        SetValue(IsOpenPropertyKey, isOpen);
    }

    private void CloseWhenHidden()
    {
        if (!IsVisible)
        {
            ClosePopup();
        }
    }

    private TokenSumIcon CreateDefaultIcon()
    {
        var icon = new TokenSumIcon { Width = DefaultIconSize, Height = DefaultIconSize };
        BindingOperations.SetBinding(
            icon,
            System.Windows.Shapes.Shape.StrokeProperty,
            new System.Windows.Data.Binding(nameof(Foreground)) { Source = this });
        return icon;
    }
}

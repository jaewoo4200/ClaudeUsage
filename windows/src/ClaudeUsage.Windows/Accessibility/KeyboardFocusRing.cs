using System.Windows;
using System.Windows.Input;

namespace ClaudeUsage.Windows.Accessibility;

/// <summary>
/// Tells a control template when to show its focus ring: only when the control got the focus while
/// the keyboard was in use. WPF also gives the focus to a clicked button, and a ring that stays
/// after a click is something neither Windows nor macOS shows.
/// </summary>
/// <remarks>It is the rule WPF has for <c>FocusVisualStyle</c>, for rings inside a template.</remarks>
public static class KeyboardFocusRing
{
    private static readonly DependencyPropertyKey IsShownPropertyKey = DependencyProperty.RegisterAttachedReadOnly(
        "IsShown",
        typeof(bool),
        typeof(KeyboardFocusRing),
        new PropertyMetadata(false));

    public static readonly DependencyProperty IsShownProperty = IsShownPropertyKey.DependencyProperty;

    /// <summary>The rings reach up to 3 outside their control, and 1 more keeps them off the edge.</summary>
    private const double RoomForRing = 4;

    // Runs when the first template asks for the property, so before any of its controls has the focus.
    static KeyboardFocusRing()
    {
        foreach (var type in new[] { typeof(UIElement), typeof(ContentElement) })
        {
            EventManager.RegisterClassHandler(
                type,
                Keyboard.GotKeyboardFocusEvent,
                new KeyboardFocusChangedEventHandler(OnFocusChanged),
                handledEventsToo: true);
            EventManager.RegisterClassHandler(
                type,
                Keyboard.LostKeyboardFocusEvent,
                new KeyboardFocusChangedEventHandler(OnFocusChanged),
                handledEventsToo: true);
        }

        EventManager.RegisterClassHandler(
            typeof(FrameworkElement),
            UIElement.GotFocusEvent,
            new RoutedEventHandler(OnFocusMoved),
            handledEventsToo: true);
    }

    private static bool IsKeyboardInUse => InputManager.Current.MostRecentInputDevice is KeyboardDevice;

    public static bool GetIsShown(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsShownProperty);
    }

    private static void OnFocusChanged(object sender, KeyboardFocusChangedEventArgs e)
    {
        // The event also passes the parents of the control.
        if (!ReferenceEquals(sender, e.OriginalSource))
        {
            return;
        }

        ((DependencyObject)sender).SetValue(
            IsShownPropertyKey,
            e.RoutedEvent == Keyboard.GotKeyboardFocusEvent && IsKeyboardInUse);
    }

    /// <summary>
    /// Scrolls a little further than WPF, which has made room for the control but not for its ring.
    /// Unlike the keyboard focus, this event does not come again when the window gets the keyboard
    /// back, so a page that was scrolled in the meantime stays where it is.
    /// </summary>
    private static void OnFocusMoved(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource)
            && sender is FrameworkElement { IsKeyboardFocused: true } element
            && IsKeyboardInUse)
        {
            element.BringIntoView(Rect.Inflate(new Rect(element.RenderSize), RoomForRing, RoomForRing));
        }
    }
}

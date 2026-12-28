using System.Windows;
using System.Windows.Media.Animation;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// The short transitions of the settings window. The final value is always set directly and the
/// animation only leads to it, so nothing depends on it: it is left out while the element is not on
/// screen yet and when Windows animations are off.
/// </summary>
public static class SettingsMotion
{
    /// <summary>Shows or hides an element of a control template by fading it.</summary>
    public static readonly DependencyProperty IsShownProperty = DependencyProperty.RegisterAttached(
        "IsShown",
        typeof(bool),
        typeof(SettingsMotion),
        new PropertyMetadata(true, OnIsShownChanged));

    /// <summary>The opacity of a shown element.</summary>
    public static readonly DependencyProperty ShownOpacityProperty = DependencyProperty.RegisterAttached(
        "ShownOpacity",
        typeof(double),
        typeof(SettingsMotion),
        new PropertyMetadata(1d));

    /// <summary>How long the fade takes.</summary>
    public static readonly DependencyProperty DurationProperty = DependencyProperty.RegisterAttached(
        "Duration",
        typeof(TimeSpan),
        typeof(SettingsMotion),
        new PropertyMetadata(TimeSpan.FromMilliseconds(150)));

    public static bool GetIsShown(DependencyObject element) => (bool)element.GetValue(IsShownProperty);

    public static void SetIsShown(DependencyObject element, bool value) => element.SetValue(IsShownProperty, value);

    public static double GetShownOpacity(DependencyObject element) => (double)element.GetValue(ShownOpacityProperty);

    public static void SetShownOpacity(DependencyObject element, double value) =>
        element.SetValue(ShownOpacityProperty, value);

    public static TimeSpan GetDuration(DependencyObject element) => (TimeSpan)element.GetValue(DurationProperty);

    public static void SetDuration(DependencyObject element, TimeSpan value) =>
        element.SetValue(DurationProperty, value);

    internal static bool CanAnimate(FrameworkElement element) =>
        element is { IsLoaded: true, IsVisible: true } && SystemMotionSettings.Current.AnimationsEnabled;

    /// <summary>Ease in and out, like the macOS transitions.</summary>
    internal static DoubleAnimation Between(double from, double to, TimeSpan duration) =>
        new(from, to, duration, FillBehavior.Stop)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut },
        };

    private static void OnIsShownChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not FrameworkElement element)
        {
            return;
        }

        var before = element.Opacity;
        var after = (bool)e.NewValue ? GetShownOpacity(element) : 0;
        element.Opacity = after;
        if (CanAnimate(element))
        {
            element.BeginAnimation(UIElement.OpacityProperty, Between(before, after, GetDuration(element)));
        }
    }
}

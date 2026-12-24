using System.Windows;
using System.Windows.Controls;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// Content of a settings card that appears only with some settings. The card grows and shrinks
/// around it in 0.18 seconds, as on macOS. Closed content cannot be reached with the keyboard.
/// </summary>
public sealed class SettingsReveal : Decorator
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen),
        typeof(bool),
        typeof(SettingsReveal),
        new FrameworkPropertyMetadata(true, (target, _) => ((SettingsReveal)target).Move()));

    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress),
        typeof(double),
        typeof(SettingsReveal),
        new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    private static readonly TimeSpan MoveDuration = TimeSpan.FromMilliseconds(180);

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>The share of the content height that is given to it now.</summary>
    private double Progress => (double)GetValue(ProgressProperty);

    protected override WpfSize MeasureOverride(WpfSize constraint)
    {
        var content = base.MeasureOverride(constraint);

        // Clipping would also cut off the focus frames of open content.
        ClipToBounds = Progress < 1;
        return new WpfSize(content.Width, content.Height * Progress);
    }

    protected override WpfSize ArrangeOverride(WpfSize arrangeSize)
    {
        Child?.Arrange(new Rect(0, 0, arrangeSize.Width, Math.Max(arrangeSize.Height, Child.DesiredSize.Height)));
        return arrangeSize;
    }

    private void Move()
    {
        var target = IsOpen ? 1d : 0d;
        var before = Visibility == Visibility.Visible ? Progress : 0;
        SetValue(ProgressProperty, target);
        if (IsOpen)
        {
            Visibility = Visibility.Visible;
        }

        if (!CanAnimate())
        {
            Settle();
            return;
        }

        var animation = SettingsMotion.Between(before, target, MoveDuration);
        animation.Completed += (_, _) => Settle();
        BeginAnimation(ProgressProperty, animation);
    }

    /// <summary>Collapsed content has no size of its own, so its parent decides whether it is on screen.</summary>
    private bool CanAnimate() =>
        System.Windows.Media.VisualTreeHelper.GetParent(this) is FrameworkElement parent
        && SettingsMotion.CanAnimate(parent);

    private void Settle() => Visibility = IsOpen ? Visibility.Visible : Visibility.Collapsed;
}

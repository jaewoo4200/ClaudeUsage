using System.Windows;
using System.Windows.Media;
using CheckBox = System.Windows.Controls.CheckBox;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// The macOS switch with its wide thumb. The styles in <c>SettingsStyles.xaml</c> give it one of the
/// three macOS sizes. To Windows it is a check box.
/// </summary>
[TemplatePart(Name = ThumbPart, Type = typeof(FrameworkElement))]
public sealed class SettingsSwitch : CheckBox
{
    private const string ThumbPart = "PART_Thumb";
    private static readonly TimeSpan SlideDuration = TimeSpan.FromMilliseconds(200);

    public static readonly DependencyProperty ThumbWidthProperty = DependencyProperty.Register(
        nameof(ThumbWidth),
        typeof(double),
        typeof(SettingsSwitch),
        new FrameworkPropertyMetadata(26d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty ThumbInsetProperty = DependencyProperty.Register(
        nameof(ThumbInset),
        typeof(Thickness),
        typeof(SettingsSwitch),
        new FrameworkPropertyMetadata(new Thickness(2), FrameworkPropertyMetadataOptions.AffectsMeasure));

    private FrameworkElement? _thumb;

    public double ThumbWidth
    {
        get => (double)GetValue(ThumbWidthProperty);
        set => SetValue(ThumbWidthProperty, value);
    }

    /// <summary>The visible track around the thumb.</summary>
    public Thickness ThumbInset
    {
        get => (Thickness)GetValue(ThumbInsetProperty);
        set => SetValue(ThumbInsetProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _thumb = GetTemplateChild(ThumbPart) as FrameworkElement;
    }

    protected override void OnChecked(RoutedEventArgs e)
    {
        base.OnChecked(e);
        SlideFrom(-1);
    }

    protected override void OnUnchecked(RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        SlideFrom(1);
    }

    /// <summary>The template already placed the thumb. It starts where it was and moves there.</summary>
    private void SlideFrom(int side)
    {
        if (_thumb is null || !SettingsMotion.CanAnimate(this))
        {
            return;
        }

        var distance = ActualWidth - ThumbWidth - ThumbInset.Left - ThumbInset.Right;
        var slide = new TranslateTransform();
        _thumb.RenderTransform = slide;
        slide.BeginAnimation(
            TranslateTransform.XProperty,
            SettingsMotion.Between(side * distance, 0, SlideDuration));
    }
}

using System.Windows;
using System.Windows.Controls;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// One row of a settings card: a round icon, a title with an explanation, and a control at the right
/// edge. The template is in <c>SettingsStyles.xaml</c>.
/// </summary>
public sealed class SettingsRow : ContentControl
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph),
        typeof(SettingsGlyph),
        typeof(SettingsRow),
        new PropertyMetadata(SettingsGlyph.Layout));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title),
        typeof(string),
        typeof(SettingsRow),
        new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description),
        typeof(string),
        typeof(SettingsRow),
        new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsDetailProperty = DependencyProperty.Register(
        nameof(IsDetail),
        typeof(bool),
        typeof(SettingsRow),
        new PropertyMetadata(false));

    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap),
        typeof(GridLength),
        typeof(SettingsRow),
        new PropertyMetadata(new GridLength(32)));

    public SettingsRow()
    {
        Focusable = false;
        IsTabStop = false;
    }

    public SettingsGlyph Glyph
    {
        get => (SettingsGlyph)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>Empty leaves the line out.</summary>
    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>Sets the description in 10 instead of 11 points, as in the companion card.</summary>
    public bool IsDetail
    {
        get => (bool)GetValue(IsDetailProperty);
        set => SetValue(IsDetailProperty, value);
    }

    /// <summary>
    /// The smallest space between text and control: two stack spacings of 12 and the least width of
    /// the spacer between them.
    /// </summary>
    public GridLength Gap
    {
        get => (GridLength)GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }
}

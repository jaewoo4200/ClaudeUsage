using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>One line of the overview: a coloured mark, a small title and a value at the right.</summary>
internal sealed class WidgetSummaryRow : Grid
{
    public const double RowHeight = 17;
    private const double IconSize = 14;
    private const double IconSpacing = 6;
    private const double SmallestValueGap = 16;

    private readonly Path _icon;
    private readonly TextBlock _value;

    /// <param name="value">The text of the value. Without it the row makes a plain one.</param>
    /// <param name="valueHost">What stands at the right when it is more than the value alone.</param>
    public WidgetSummaryRow(Path icon, string titleKey, TextBlock? value = null, FrameworkElement? valueHost = null)
    {
        _icon = icon ?? throw new ArgumentNullException(nameof(icon));
        _value = value ?? CreateValue();
        Height = RowHeight;
        ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(IconSize) });
        ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ColumnDefinitions.Add(new ColumnDefinition());

        var title = WidgetParts.Text(9, FontWeights.Medium, "TertiaryTextBrush");
        title.Margin = new Thickness(IconSpacing, 0, SmallestValueGap, 0);
        title.SetResourceReference(TextBlock.TextProperty, L10n.ResourcePrefix + titleKey);
        SetColumn(title, 1);

        // Aligns its child to the right and makes it smaller when the column is too narrow.
        var shrinking = new ShrinkingText
        {
            Child = valueHost ?? _value,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SetColumn(shrinking, 2);
        Children.Add(icon);
        Children.Add(title);
        Children.Add(shrinking);
    }

    public string Value
    {
        get => _value.Text;
        set => _value.Text = value;
    }

    /// <summary>The resource key of the mark's colour.</summary>
    public void SetIconBrush(string brush) => _icon.SetResourceReference(Shape.StrokeProperty, brush);

    public static TextBlock CreateValue(string brush = "PrimaryTextBrush")
    {
        var value = WidgetParts.Text(10, FontWeights.Bold, brush);
        value.TextTrimming = TextTrimming.CharacterEllipsis;
        return value;
    }
}

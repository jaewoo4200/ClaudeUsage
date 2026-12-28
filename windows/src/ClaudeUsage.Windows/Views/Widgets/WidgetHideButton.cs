using System.Windows;
using Button = System.Windows.Controls.Button;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>The minus sign that hides one widget. Every widget has exactly one.</summary>
internal static class WidgetHideButton
{
    private const double Size = 22;

    public static Button Create(WidgetScope scope)
    {
        var button = WidgetParts.Button("widget-hide", new CornerRadius(5), "WidgetSecondarySurfaceBrush");
        button.Width = Size;
        button.Height = Size;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Content = WidgetGlyphs.Minus("SecondaryTextBrush");
        WidgetParts.Describe(button, "widget_hide_this");
        button.Click += (_, _) => scope.Hide();
        return button;
    }
}

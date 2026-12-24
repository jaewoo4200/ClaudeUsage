using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Services;
using Button = System.Windows.Controls.Button;
using MediaBrushes = System.Windows.Media.Brushes;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>Small elements that every widget layout uses. All of them follow the app theme.</summary>
internal static class WidgetParts
{
    /// <summary>The distance between two things below each other in a 240 wide widget.</summary>
    public const double Spacing = 8;

    public static Border HorizontalDivider(double spacing = Spacing) =>
        Divider(new Thickness(0, spacing, 0, 0), isVertical: false);

    public static Border VerticalDivider() => Divider(default, isVertical: true);

    /// <summary>A line of text with the macOS line height.</summary>
    /// <param name="brush">The resource key of the colour.</param>
    public static TextBlock Text(double size, FontWeight weight, string brush, string text = "")
    {
        var block = UiText.Create(size, weight, Colors.Transparent, text);
        block.VerticalAlignment = VerticalAlignment.Center;
        block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    /// <summary>
    /// A button without the Windows look. The background shows while the pointer is over it, and an
    /// outline shows only where the keyboard is.
    /// </summary>
    /// <param name="hoverBrush">The resource key of the background under the pointer.</param>
    /// <param name="background">The resource key of the background at rest, or null for none.</param>
    public static Button Button(
        string automationId,
        CornerRadius corners,
        string? hoverBrush = null,
        string? background = null)
    {
        var button = new Button
        {
            Template = ButtonTemplate(corners, hoverBrush),
            Background = MediaBrushes.Transparent,
            FocusVisualStyle = null,
            Padding = default,
        };
        if (background is not null)
        {
            button.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, background);
        }

        AutomationProperties.SetAutomationId(button, automationId);
        return button;
    }

    /// <summary>Tooltip and spoken name are the same text and follow the language.</summary>
    public static void Describe(FrameworkElement element, string key)
    {
        element.SetResourceReference(FrameworkElement.ToolTipProperty, L10n.ResourcePrefix + key);
        element.SetResourceReference(AutomationProperties.NameProperty, L10n.ResourcePrefix + key);
    }

    private static Border Divider(Thickness margin, bool isVertical)
    {
        var line = new Border { Margin = margin, SnapsToDevicePixels = true };
        if (isVertical)
        {
            line.Width = 1;
        }
        else
        {
            line.Height = 1;
        }

        line.SetResourceReference(Border.BackgroundProperty, "SectionDividerBrush");
        return line;
    }

    private static ControlTemplate ButtonTemplate(CornerRadius corners, string? hoverBrush)
    {
        var face = new FrameworkElementFactory(typeof(Border), "Face");
        face.SetValue(Border.CornerRadiusProperty, corners);
        face.SetValue(
            Border.BackgroundProperty,
            new TemplateBindingExtension(System.Windows.Controls.Control.BackgroundProperty));
        var outline = new FrameworkElementFactory(typeof(Border), "Outline");
        outline.SetValue(Border.CornerRadiusProperty, corners);
        outline.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        outline.SetValue(UIElement.IsHitTestVisibleProperty, false);
        var root = new FrameworkElementFactory(typeof(Grid));
        root.AppendChild(face);
        root.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        root.AppendChild(outline);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = root };
        if (hoverBrush is not null)
        {
            var hovered = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hovered.Setters.Add(new Setter(
                Border.BackgroundProperty, new DynamicResourceExtension(hoverBrush), "Face"));
            template.Triggers.Add(hovered);
        }

        var focused = new Trigger { Property = UIElement.IsKeyboardFocusedProperty, Value = true };
        focused.Setters.Add(new Setter(
            Border.BorderBrushProperty, new DynamicResourceExtension("AccentBrush"), "Outline"));
        template.Triggers.Add(focused);
        template.Seal();
        return template;
    }
}

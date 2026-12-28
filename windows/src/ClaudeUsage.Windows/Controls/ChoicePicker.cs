using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// Makes a list a picker that always has one choice, like the buttons and segments of macOS. WPF
/// takes the selection away on Ctrl+click and Ctrl+Space, and the setting behind it cannot be empty.
/// </summary>
public static class ChoicePicker
{
    public static readonly DependencyProperty AlwaysHasChoiceProperty = DependencyProperty.RegisterAttached(
        "AlwaysHasChoice",
        typeof(bool),
        typeof(ChoicePicker),
        new PropertyMetadata(false, OnAlwaysHasChoiceChanged));

    public static bool GetAlwaysHasChoice(DependencyObject element) =>
        (bool)element.GetValue(AlwaysHasChoiceProperty);

    public static void SetAlwaysHasChoice(DependencyObject element, bool value) =>
        element.SetValue(AlwaysHasChoiceProperty, value);

    private static void OnAlwaysHasChoiceChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not Selector picker)
        {
            return;
        }

        picker.SelectionChanged -= OnSelectionChanged;
        if ((bool)e.NewValue)
        {
            picker.SelectionChanged += OnSelectionChanged;
        }
    }

    private static void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is Selector { SelectedItem: null } picker)
        {
            // Selects the stored value again and removes the error of the empty one.
            picker.GetBindingExpression(Selector.SelectedValueProperty)?.UpdateTarget();
        }
    }
}

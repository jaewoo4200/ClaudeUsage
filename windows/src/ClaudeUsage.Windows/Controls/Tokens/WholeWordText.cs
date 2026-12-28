using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// Wraps Korean between words, as macOS does. WPF may break a line after any Hangul syllable and
/// inside the unit "%p/h", so their parts are tied together with invisible word joiners. Screen
/// readers get the text without them.
/// </summary>
public static partial class WholeWordText
{
    private const string WordJoiner = "\u2060";

    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text",
        typeof(string),
        typeof(WholeWordText),
        new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(TextBlock element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (string?)element.GetValue(TextProperty);
    }

    /// <summary>Use this instead of <see cref="TextBlock.Text"/> on a text that wraps.</summary>
    public static void SetText(TextBlock element, string? value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(TextProperty, value);
    }

    internal static string Join(string text) => InsideWords().Replace(text, WordJoiner);

    /// <summary>What a text from <see cref="Join"/> says, without the joiners.</summary>
    internal static string Plain(string text) => text.Replace(WordJoiner, string.Empty, StringComparison.Ordinal);

    private static void OnTextChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TextBlock block)
        {
            return;
        }

        var text = (string?)e.NewValue ?? string.Empty;
        block.Text = Join(text);
        AutomationProperties.SetName(block, text);
    }

    [GeneratedRegex(
        @"(?<=[\uAC00-\uD7A3])(?=[\uAC00-\uD7A3])|(?<=%)(?=p/h)|(?<=%p/)(?=h)",
        RegexOptions.CultureInvariant)]
    private static partial Regex InsideWords();
}

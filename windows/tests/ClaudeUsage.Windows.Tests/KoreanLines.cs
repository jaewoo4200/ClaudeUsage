using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Finds the places where a laid out text breaks a line inside a Korean word.</summary>
internal static class KoreanLines
{
    private const char WordJoiner = '\u2060';

    /// <summary>Fails when a shown text below <paramref name="root"/> does not wrap between words.</summary>
    public static void AssertWholeWords(DependencyObject root) => Assert.Empty(SplitWords(root));

    /// <summary>What the text says, without the marks that hold its words together.</summary>
    public static string PlainText(this TextBlock text) => text.Text.Replace(WordJoiner.ToString(), string.Empty);

    /// <summary>The syllables on both sides of each such line break.</summary>
    public static IReadOnlyList<string> SplitWords(DependencyObject root) =>
    [
        .. WpfTestHost.Descendants<TextBlock>(root).Where(IsShown).SelectMany(SplitWords),
        .. WpfTestHost.Descendants<System.Windows.Controls.TextBox>(root).Where(IsShown).SelectMany(SplitWords),
    ];

    private static IEnumerable<string> SplitWords(TextBlock text)
    {
        // Asking for a position turns a plain text into one with lines, which needs a new layout.
        var line = text.ContentStart;
        text.UpdateLayout();
        while (line.GetLineStartPosition(1, out var moved) is { } next && moved == 1)
        {
            if (Split(
                next.GetTextInRun(LogicalDirection.Backward),
                next.GetTextInRun(LogicalDirection.Forward),
                text.Text) is { } split)
            {
                yield return split;
            }

            line = next;
        }
    }

    private static IEnumerable<string> SplitWords(System.Windows.Controls.TextBox text)
    {
        for (var line = 1; line < text.LineCount; line++)
        {
            var start = text.GetCharacterIndexFromLineIndex(line);
            if (Split(text.Text[..start], text.Text[start..], text.Text) is { } split)
            {
                yield return split;
            }
        }
    }

    private static string? Split(string before, string after, string text)
    {
        var last = before.TrimEnd(WordJoiner).LastOrDefault();
        var first = after.TrimStart(WordJoiner).FirstOrDefault();
        return IsSyllable(last) && IsSyllable(first)
            ? $"{last}|{first} in \"{text.Replace(WordJoiner.ToString(), string.Empty)}\""
            : null;
    }

    private static bool IsSyllable(char character) => character is >= '\uAC00' and <= '\uD7A3';

    /// <summary>Also true for a view that is laid out without a window.</summary>
    private static bool IsShown(FrameworkElement element)
    {
        for (DependencyObject? current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: not Visibility.Visible })
            {
                return false;
            }
        }

        return element.ActualWidth > 0;
    }
}

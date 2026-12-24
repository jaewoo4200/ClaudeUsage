using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using MediaColor = System.Windows.Media.Color;
using MediaFontFamily = System.Windows.Media.FontFamily;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// Text blocks with the line heights macOS gives the same font sizes. Segoe UI and Malgun Gothic
/// are taller, which would make every row a few points higher.
/// </summary>
internal static class UiText
{
    /// <summary>Capital height of Segoe UI Variable divided by its font size.</summary>
    public const double CapRatio = 0.7;

    /// <summary>Where WPF puts the baseline of Segoe UI Variable inside a fixed line height.</summary>
    private const double BaselineShare = 1.079 / 1.33;

    private const double DefaultLineHeightRatio = 1.2;
    private const double SmallestDisplaySize = 20;

    private static readonly MediaFontFamily TextFamily = new("Segoe UI Variable Text, Segoe UI");
    private static readonly MediaFontFamily DisplayFamily = new("Segoe UI Variable Display, Segoe UI");
    private static readonly MediaFontFamily HeavyFamily = new("Segoe UI Black, Segoe UI");

    /// <summary>macOS "heavy". Segoe UI Variable has no weight above bold.</summary>
    public static readonly Typeface HeavyTypeface = new(
        HeavyFamily,
        FontStyles.Normal,
        FontWeights.Black,
        FontStretches.Normal);

    public static readonly Typeface BoldTypeface = new(
        TextFamily,
        FontStyles.Normal,
        FontWeights.Bold,
        FontStretches.Normal);

    private static readonly Dictionary<double, double> LineHeights = new()
    {
        [9] = 11,
        [10] = 13,
        [10.5] = 13,
        [11] = 14,
        [12] = 15,
        [13] = 16,
        [15] = 18,
        [20] = 24,
        [22] = 26,
        [26] = 30,
        [32] = 38,
    };

    private static readonly ConcurrentDictionary<(char Character, double Size), double> LeadingInks = new();

    public static double LineHeight(double fontSize) =>
        LineHeights.TryGetValue(fontSize, out var height)
            ? height
            : Math.Round(fontSize * DefaultLineHeightRatio, MidpointRounding.AwayFromZero);

    public static double Baseline(double fontSize) => LineHeight(fontSize) * BaselineShare;

    public static TextBlock Create(double fontSize, FontWeight weight, MediaColor color, string text = "")
    {
        var isHeavy = weight == FontWeights.ExtraBold;
        var block = new TextBlock
        {
            Text = text,
            FontFamily = isHeavy ? HeavyFamily : fontSize >= SmallestDisplaySize ? DisplayFamily : TextFamily,
            FontWeight = isHeavy ? FontWeights.Black : weight,
            Foreground = color.ToBrush(),
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };
        Typography.SetNumeralAlignment(block, FontNumeralAlignment.Tabular);
        SetSize(block, fontSize);
        return block;
    }

    public static void SetSize(TextBlock block, double fontSize)
    {
        block.FontSize = fontSize;
        block.LineHeight = LineHeight(fontSize);
    }

    /// <summary>Distance from the left edge to the first ink of a semibold row label.</summary>
    public static double LeadingInk(string text, double fontSize) =>
        text.Length == 0 ? 0 : LeadingInks.GetOrAdd((text[0], fontSize), static key =>
        {
            var typeface = new Typeface(TextFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
            var formatted = new FormattedText(
                key.Character.ToString(),
                CultureInfo.InvariantCulture,
                System.Windows.FlowDirection.LeftToRight,
                typeface,
                key.Size,
                System.Windows.Media.Brushes.Black,
                pixelsPerDip: 1);
            var bounds = formatted.BuildGeometry(new System.Windows.Point(0, 0)).Bounds;
            return bounds.IsEmpty ? 0 : bounds.X;
        });
}

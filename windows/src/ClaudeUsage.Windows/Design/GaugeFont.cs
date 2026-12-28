using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using MediaFontFamily = System.Windows.Media.FontFamily;

namespace ClaudeUsage.Windows.Design;

/// <summary>Lowest and highest ink of a set of glyphs, as a share of the capital height.</summary>
internal readonly record struct InkRange(double Bottom, double Top)
{
    /// <summary>
    /// The capital height whose ink exactly fills <paramref name="height"/>, and how far to raise
    /// text that is centred on its capitals so that its ink is centred instead.
    /// </summary>
    public (double Cap, double Raise) Fit(double height)
    {
        var cap = height / (Top - Bottom);
        return (cap, cap * (1 - Top - Bottom) / 2);
    }
}

/// <summary>
/// One font face as outlines. Gauges place text by its ink and split glyphs between two colours,
/// which WPF text elements cannot do.
/// </summary>
internal sealed class GaugeFont
{
    private const double OutlineEmSize = 100;

    // OpenType "tnum" glyphs zero.tf to nine.tf of the bundled BarlowCondensed-Light.ttf.
    private const ushort BarlowTabularZero = 499;
    private const string BarlowUri =
        "pack://application:,,,/ClaudeUsage.Windows;component/Resources/Fonts/BarlowCondensed-Light.ttf";

    private static readonly Lazy<GaugeFont> LazyPercent = new(() =>
        new GaugeFont(SystemFace("Arial", FontWeights.Bold), tabularZero: null));

    private static readonly Lazy<GaugeFont> LazyTimer = new(LoadTimer);

    private readonly GlyphTypeface _face;
    private readonly ushort? _tabularZero;
    private readonly ConcurrentDictionary<ushort, Geometry> _outlines = new();

    private GaugeFont(GlyphTypeface face, ushort? tabularZero)
    {
        _face = face;
        _tabularZero = tabularZero;
        CapRatio = face.CapsHeight;
        DigitInk = MeasureInk("0123456789");
    }

    /// <summary>Percent digits and provider names. Arial Bold stands in for Helvetica Neue Bold.</summary>
    public static GaugeFont Percent => LazyPercent.Value;

    /// <summary>Remaining time: the bundled Barlow Condensed Light with fixed-width digits.</summary>
    public static GaugeFont Timer => LazyTimer.Value;

    /// <summary>Capital height divided by font size.</summary>
    public double CapRatio { get; }

    public InkRange DigitInk { get; }

    public bool IsBundled => _tabularZero is not null;

    public ushort Glyph(char character)
    {
        if (_tabularZero is { } zero && char.IsAsciiDigit(character))
        {
            return (ushort)(zero + character - '0');
        }

        return _face.CharacterToGlyphMap.TryGetValue(character, out var glyph) ? glyph : (ushort)0;
    }

    /// <summary>Advance width as a share of the font size.</summary>
    public double Advance(ushort glyph) => _face.AdvanceWidths[glyph];

    /// <summary>Distance from the origin to the first ink, as a share of the font size.</summary>
    public double LeftBearing(ushort glyph) => _face.LeftSideBearings[glyph];

    /// <summary>The glyph at a font size of 1, with its origin on the baseline and y pointing down.</summary>
    public Geometry Outline(ushort glyph) => _outlines.GetOrAdd(glyph, key =>
    {
        var outline = _face.GetGlyphOutline(key, OutlineEmSize, OutlineEmSize).Clone();
        outline.Transform = new ScaleTransform(1 / OutlineEmSize, 1 / OutlineEmSize);
        outline.Freeze();
        return outline;
    });

    /// <summary>Ink of <paramref name="characters"/> as a share of the capital height.</summary>
    public InkRange MeasureInk(string characters)
    {
        var bounds = Rect.Empty;
        foreach (var character in characters)
        {
            bounds.Union(Outline(Glyph(character)).Bounds);
        }

        return bounds.IsEmpty ? new InkRange(0, 1) : new InkRange(-bounds.Bottom / CapRatio, -bounds.Top / CapRatio);
    }

    private static GaugeFont LoadTimer()
    {
        // The type initializer of Application makes pack URIs work, also when no instance exists.
        _ = System.Windows.Application.Current;
        try
        {
            return new GaugeFont(new GlyphTypeface(new Uri(BarlowUri)), BarlowTabularZero);
        }
        catch (Exception exception) when (exception
            is IOException or FileFormatException or UnauthorizedAccessException or ExternalException)
        {
            // Windows can be told to refuse fonts outside its own font folder.
            return new GaugeFont(SystemFace("Segoe UI", FontWeights.Light), tabularZero: null);
        }
    }

    private static GlyphTypeface SystemFace(string family, FontWeight weight)
    {
        foreach (var name in new[] { family, "Segoe UI", "Tahoma" })
        {
            var typeface = new Typeface(new MediaFontFamily(name), FontStyles.Normal, weight, FontStretches.Normal);
            if (typeface.TryGetGlyphTypeface(out var face))
            {
                return face;
            }
        }

        throw new InvalidOperationException($"No usable font for {family}.");
    }
}

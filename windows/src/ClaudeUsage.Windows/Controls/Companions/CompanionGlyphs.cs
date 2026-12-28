using System.Windows.Media;
using ClaudeUsage.Core.Models;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

internal enum CompanionGlyph
{
    Bolt,
    Drop,
    Sparkles,
    Z,
    Flame,
    Leaf,
    Book,
    Paw,
}

/// <summary>
/// Small symbols drawn for this app. The macOS symbols may only be used on Apple platforms, so
/// these have the same size and meaning but their own outlines. (0, 0) is the middle of the line of
/// text the symbol would stand on, which is not always the middle of its outline.
/// </summary>
internal static class CompanionGlyphs
{
    private static readonly Point StatusCenter = new(81, 21);

    private static readonly IReadOnlyDictionary<CompanionGlyph, Geometry> Outlines =
        new Dictionary<CompanionGlyph, string>
        {
            [CompanionGlyph.Bolt] =
                "M 0.9,-5.2 L -4.15,2 L -0.6,2 L -1.7,7.2 L 4.15,-0.45 L 0.4,-0.45 Z",
            [CompanionGlyph.Drop] =
                "M 0,-5.6 C 0,-5.6 -3.8,-1.1 -3.8,1.8 C -3.8,4.1 -2.1,5.6 0,5.6 C 2.1,5.6 3.8,4.1 3.8,1.8 "
                + "C 3.8,-1.1 0,-5.6 0,-5.6 Z",
            [CompanionGlyph.Sparkles] =
                "M 1,-2.15 C 1.35,0.7 2.0,1.35 5,1.8 C 2.0,2.25 1.35,2.9 1,5.75 C 0.65,2.9 0,2.25 -3,1.8 "
                + "C 0,1.35 0.65,0.7 1,-2.15 Z "
                + "M -2.8,-4.1 C -2.6,-2.55 -2.2,-2.15 -0.6,-1.9 C -2.2,-1.65 -2.6,-1.25 -2.8,0.3 "
                + "C -3,-1.25 -3.4,-1.65 -5,-1.9 C -3.4,-2.15 -3,-2.55 -2.8,-4.1 Z "
                + "M 1.1,-5.75 C 1.23,-4.75 1.5,-4.48 2.5,-4.35 C 1.5,-4.22 1.23,-3.95 1.1,-2.95 "
                + "C 0.97,-3.95 0.7,-4.22 -0.3,-4.35 C 0.7,-4.48 0.97,-4.75 1.1,-5.75 Z",
            [CompanionGlyph.Z] =
                "M -2.4,-1.9 L 2.5,-1.9 L 2.5,-0.7 L -0.4,2.45 L 2.6,2.45 L 2.6,3.9 L -2.6,3.9 L -2.6,2.65 "
                + "L 0.3,-0.45 L -2.4,-0.45 Z",
            [CompanionGlyph.Flame] =
                "F0 M 0.6,-9.9 C 1.2,-6.2 6.25,-3.6 6.25,2.9 C 6.25,7.1 3.6,9.9 0,9.9 C -3.6,9.9 -6.25,7.1 -6.25,3 "
                + "C -6.25,0 -4.6,-2 -3.4,-3.6 C -3,-2.2 -2.4,-1.4 -1.6,-0.9 C -1.6,-4 -1.4,-7.4 0.6,-9.9 Z "
                + "M 0.3,1.2 C 0.1,2.8 -2.4,3.8 -2.4,6 C -2.4,7.6 -1.4,8.5 0.1,8.5 C 1.7,8.5 2.7,7.5 2.7,5.9 "
                + "C 2.7,3.9 1.2,2.9 0.3,1.2 Z",
            [CompanionGlyph.Leaf] =
                "F0 M -7.5,1.2 C -6.6,-3.9 -1.5,-5.6 6.9,-4.6 C 6.6,1.6 3.4,5.4 -1.6,5 C -3.2,4.9 -4.4,4.2 -5.2,3.2 "
                + "C -5.8,3.8 -6.2,4.6 -6.4,5.4 L -7.5,5 C -7.1,3.9 -6.6,3 -6,2.2 C -4,0 -1,-1.4 3.4,-2 "
                + "L 3.3,-2.5 C -1.2,-2.2 -4.6,-0.9 -7.5,1.2 Z",
            [CompanionGlyph.Book] =
                "F0 M -6.4,-6 C -6.4,-7.3 -5.5,-8 -4.3,-8 L 5.2,-8 C 5.9,-8 6.4,-7.5 6.4,-6.8 L 6.4,4 "
                + "C 6.4,4.6 6,5 5.5,5.1 L 5.5,6.7 C 6.1,6.8 6.4,7 6.4,7.4 C 6.4,7.8 6.1,8 5.7,8 L -4.2,8 "
                + "C -5.5,8 -6.4,7.1 -6.4,5.8 Z "
                + "M -4.9,5.9 C -4.9,6.4 -4.6,6.7 -4.1,6.7 L 4.3,6.7 L 4.3,5.2 L -4.1,5.2 "
                + "C -4.6,5.2 -4.9,5.5 -4.9,5.9 Z M -4.1,-6.8 L -4.1,3.9 L -3.1,3.9 L -3.1,-6.8 Z",
            [CompanionGlyph.Paw] =
                "M 0,-0.4 C 2.6,-0.4 5.2,2.6 5.2,4.7 C 5.2,6.2 4,6.8 2.7,6.4 C 1.7,6.1 0.9,5.9 0,5.9 "
                + "C -0.9,5.9 -1.7,6.1 -2.7,6.4 C -4,6.8 -5.2,6.2 -5.2,4.7 C -5.2,2.6 -2.6,-0.4 0,-0.4 Z "
                + "M -2.3,-6.8 C -1.2,-6.8 -0.5,-5.5 -0.5,-4.1 C -0.5,-2.7 -1.2,-1.7 -2.2,-1.7 "
                + "C -3.3,-1.7 -4.1,-2.9 -4.1,-4.3 C -4.1,-5.7 -3.4,-6.8 -2.3,-6.8 Z "
                + "M 2.3,-6.8 C 3.4,-6.8 4.1,-5.7 4.1,-4.3 C 4.1,-2.9 3.3,-1.7 2.2,-1.7 "
                + "C 1.2,-1.7 0.5,-2.7 0.5,-4.1 C 0.5,-5.5 1.2,-6.8 2.3,-6.8 Z "
                + "M -5.6,-2.9 C -4.6,-2.9 -3.8,-1.8 -3.8,-0.6 C -3.8,0.5 -4.4,1.2 -5.2,1.2 "
                + "C -6.2,1.2 -7,0.1 -7,-1.1 C -7,-2.2 -6.5,-2.9 -5.6,-2.9 Z "
                + "M 5.6,-2.9 C 6.5,-2.9 7,-2.2 7,-1.1 C 7,0.1 6.2,1.2 5.2,1.2 "
                + "C 4.4,1.2 3.8,0.5 3.8,-0.6 C 3.8,-1.8 4.6,-2.9 5.6,-2.9 Z",
        }.ToDictionary(entry => entry.Key, entry => Geometry.Parse(entry.Value));

    /// <summary>The symbol at a place, turned clockwise after it was mirrored and scaled.</summary>
    public static Geometry At(
        CompanionGlyph glyph,
        Point center,
        double scale = 1,
        bool mirrored = false,
        double degrees = 0)
    {
        var matrix = Matrix.Identity;
        matrix.Scale(mirrored ? -scale : scale, scale);
        matrix.Rotate(degrees);
        matrix.Translate(center.X, center.Y);
        var geometry = Outlines[glyph].Clone();
        geometry.Transform = new MatrixTransform(matrix);
        geometry.Freeze();
        return geometry;
    }

    public static CompanionGlyph? ForMood(PetMood mood) => mood switch
    {
        PetMood.Focused => CompanionGlyph.Bolt,
        PetMood.Sleepy => CompanionGlyph.Z,
        PetMood.Tired => CompanionGlyph.Drop,
        PetMood.Refreshed => CompanionGlyph.Sparkles,
        _ => null,
    };

    /// <summary>The symbol at the top right of every character except Kumo, which has weather.</summary>
    public static void DrawStatus(CompanionScene scene)
    {
        if (ForMood(scene.Mood) is not { } glyph)
        {
            return;
        }

        var mark = scene.Path(At(glyph, StatusCenter), scene.State, id: $"Companion.StatusGlyph.{glyph}");
        scene.Fade(mark, pose => pose.GlyphOpacity, MimoLoopPart.Mark);
    }
}

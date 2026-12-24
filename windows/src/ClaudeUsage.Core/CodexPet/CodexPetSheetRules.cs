using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>One cell of a pet sheet, counted from the top left.</summary>
public readonly record struct CodexPetPose(int Row, int Column);

/// <summary>
/// The sprite-sheet format of Codex pets: eight columns of 12:13 cells in nine rows (version 1)
/// or eleven rows (version 2). Ported from the macOS <c>CodexPetReader.rows</c> and
/// <c>CodexPetStore.pose</c>.
/// </summary>
public static class CodexPetSheetRules
{
    public const int Columns = 8;
    public const int MaximumSide = 8192;
    public const int MaximumPixels = 16_777_216;

    /// <summary>How long one frame stays on screen, for every mood and animation mode.</summary>
    public static readonly TimeSpan FrameDuration = TimeSpan.FromMilliseconds(160);

    private const int CellWidthRatio = 12;
    private const int CellHeightRatio = 13;

    private static readonly int[] SupportedRows = [9, 11];

    // Only rows 0 to 8 are ever shown. Sheets may hold spare cells, so this is not derived from them.
    private static readonly int[] FrameCounts = [6, 8, 8, 4, 5, 8, 6, 6, 6];

    /// <summary>The number of rows of a sheet of this size, or null when it is not a pet sheet.</summary>
    /// <param name="width">Width in pixels.</param>
    /// <param name="height">Height in pixels.</param>
    /// <param name="expected">The only accepted number of rows, or null for any.</param>
    public static int? Rows(int width, int height, int? expected)
    {
        if (width is < 1 or > MaximumSide
            || height is < 1 or > MaximumSide
            || (long)width * height > MaximumPixels
            || width % Columns != 0)
        {
            return null;
        }

        foreach (var rows in SupportedRows)
        {
            if ((expected is null || expected == rows)
                && height % rows == 0
                && width / Columns * CellHeightRatio == height / rows * CellWidthRatio)
            {
                return rows;
            }
        }

        return null;
    }

    /// <summary>The cell to show for a mood at a point of the animation clock.</summary>
    public static CodexPetPose Pose(PetMood mood, TimeSpan time)
    {
        var row = mood switch
        {
            PetMood.Focused => 7,
            PetMood.Tired or PetMood.Sleepy => 5,
            PetMood.Refreshed => 3,
            PetMood.Waiting => 6,
            _ => 0,
        };
        var frame = Math.Max(0, time.Ticks) / FrameDuration.Ticks;
        return new CodexPetPose(row, (int)(frame % FrameCounts[row]));
    }
}

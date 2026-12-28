using System.Windows;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>The sizes in which the three layouts of a companion differ.</summary>
internal sealed record CompanionLayoutMetrics
{
    public required double AvatarGap { get; init; }

    public required VerticalAlignment Alignment { get; init; }

    public required double NameSize { get; init; }

    /// <summary>Not a number when the row is as high as its text.</summary>
    public required double NameRowHeight { get; init; }

    public required double BadgeGap { get; init; }

    public required double BadgeSize { get; init; }

    public required Thickness BadgePadding { get; init; }

    public required double RowGap { get; init; }

    public required double MessageSize { get; init; }

    public required FontWeight MessageWeight { get; init; }

    public required double MessageLineHeight { get; init; }

    public required int MessageLines { get; init; }

    public required double MessageMinimumHeight { get; init; }

    public required double DetailSize { get; init; }

    public required FontWeight DetailWeight { get; init; }

    public required double DetailRowHeight { get; init; }

    public required double DetailMinimumScale { get; init; }

    public required double SparklineGap { get; init; }

    public required System.Windows.Size SparklineSize { get; init; }

    public static CompanionLayoutMetrics For(CompanionPresentationMode mode) => mode switch
    {
        CompanionPresentationMode.Summary => Summary,
        CompanionPresentationMode.Wide => Wide,
        _ => Compact,
    };

    private static CompanionLayoutMetrics Summary { get; } = new()
    {
        AvatarGap = 12,
        Alignment = VerticalAlignment.Center,
        NameSize = 13,
        NameRowHeight = double.NaN,
        BadgeGap = 6,
        BadgeSize = 10,
        BadgePadding = new Thickness(6, 2, 6, 2),
        RowGap = 5,
        MessageSize = 11,
        MessageWeight = FontWeights.Medium,
        MessageLineHeight = 14,
        MessageLines = 2,
        MessageMinimumHeight = 0,
        DetailSize = 10,
        DetailWeight = FontWeights.SemiBold,
        DetailRowHeight = double.NaN,
        DetailMinimumScale = 1,
        SparklineGap = 20,
        SparklineSize = new System.Windows.Size(60, 20),
    };

    private static CompanionLayoutMetrics Compact { get; } = new()
    {
        AvatarGap = 9,
        Alignment = VerticalAlignment.Top,
        NameSize = 12,
        NameRowHeight = 16,
        BadgeGap = 5,
        BadgeSize = 8.5,
        BadgePadding = new Thickness(5, 2, 5, 2),
        RowGap = 2,
        MessageSize = 9.2,
        MessageWeight = FontWeights.SemiBold,
        MessageLineHeight = 11.5,
        MessageLines = 3,
        MessageMinimumHeight = 28,
        DetailSize = 8.5,
        DetailWeight = FontWeights.Medium,
        DetailRowHeight = 14,
        DetailMinimumScale = 0.78,
        SparklineGap = 10,
        SparklineSize = new System.Windows.Size(34, 13),
    };

    private static CompanionLayoutMetrics Wide { get; } = Compact with
    {
        AvatarGap = 10,
        Alignment = VerticalAlignment.Center,
        SparklineSize = new System.Windows.Size(30, 13),
    };
}

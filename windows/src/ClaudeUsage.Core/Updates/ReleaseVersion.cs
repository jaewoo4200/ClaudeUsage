using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace ClaudeUsage.Core.Updates;

/// <summary>
/// A stable version with exactly three numbers. Anything else (a suffix such as
/// <c>-alpha</c>, a fourth part) is not a release the app may offer or compare with.
/// </summary>
public sealed record ReleaseVersion(long Major, long Minor, long Patch) : IComparable<ReleaseVersion>
{
    private const int PartCount = 3;

    /// <summary>Accepts <c>1.8.2</c> and <c>v1.8.2</c>.</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out ReleaseVersion? version)
    {
        version = null;
        if (text is null)
        {
            return false;
        }

        var parts = (text.StartsWith('v') ? text[1..] : text).Split('.');
        if (parts.Length != PartCount)
        {
            return false;
        }

        var numbers = new long[PartCount];
        for (var index = 0; index < PartCount; index++)
        {
            if (!parts[index].All(char.IsAsciiDigit)
                || !long.TryParse(
                    parts[index],
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out numbers[index]))
            {
                return false;
            }
        }

        version = new ReleaseVersion(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    public int CompareTo(ReleaseVersion? other) => other is null
        ? 1
        : (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));

    public static bool operator <(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) < 0;

    public static bool operator >(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) > 0;

    public static bool operator <=(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) <= 0;

    public static bool operator >=(ReleaseVersion left, ReleaseVersion right) => left.CompareTo(right) >= 0;

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}");
}

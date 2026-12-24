using System.Globalization;
using System.Text.RegularExpressions;

namespace ClaudeUsage.Core.Parsing;

/// <summary>Reads the ISO 8601 date-times claude.ai sends, with or without fractional seconds.</summary>
public static partial class ClaudeTimestamp
{
    /// <summary>A point and the seven digits .NET keeps. claude.ai sends six, but more are allowed.</summary>
    private const int MaximumFractionLength = 8;

    private const int OffsetWithoutColonLength = 5;

    /// <summary>
    /// Returns null unless date, time and zone are all present: a bare date or a local time would
    /// turn into a reset time claude.ai never stated.
    /// </summary>
    public static DateTimeOffset? Parse(string? raw)
    {
        // The format below accepts a text without a zone as local time, so the shape comes first.
        var match = Shape().Match(raw?.Trim() ?? string.Empty);
        if (!match.Success)
        {
            return null;
        }

        var fraction = match.Groups["fraction"].Value;
        if (fraction.Length > MaximumFractionLength)
        {
            fraction = fraction[..MaximumFractionLength];
        }

        var zone = match.Groups["zone"].Value;
        if (zone.Length == OffsetWithoutColonLength)
        {
            zone = zone.Insert(3, ":");
        }

        return DateTimeOffset.TryParseExact(
            match.Groups["seconds"].Value + fraction + zone,
            "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var value)
            ? value
            : null;
    }

    [GeneratedRegex(
        @"^(?<seconds>[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2})(?<fraction>\.[0-9]+)?(?<zone>Z|[+-][0-9]{2}:?[0-9]{2})$",
        RegexOptions.CultureInvariant)]
    private static partial Regex Shape();
}

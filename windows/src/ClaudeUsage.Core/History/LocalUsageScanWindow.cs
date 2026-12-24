namespace ClaudeUsage.Core.History;

/// <summary>
/// The part of today that has already passed. Records before <see cref="Start"/> belong to an
/// earlier day; records after <see cref="Now"/> do not count yet.
/// </summary>
public sealed record LocalUsageScanWindow(DateTimeOffset Start, DateTimeOffset Now)
{
    public static LocalUsageScanWindow ForToday(DateTimeOffset now, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);
        var midnight = TimeZoneInfo.ConvertTime(now, timeZone).Date;
        return new LocalUsageScanWindow(new DateTimeOffset(midnight, OffsetAt(midnight, timeZone)), now);
    }

    // When clocks go back over midnight it happens twice and the day starts at the first one,
    // which has the larger offset. When clocks skip midnight, the offset used before the change
    // turns the missing time into the moment of the change, the first valid instant of the day.
    private static TimeSpan OffsetAt(DateTime midnight, TimeZoneInfo timeZone) =>
        timeZone.IsAmbiguousTime(midnight)
            ? timeZone.GetAmbiguousTimeOffsets(midnight).Max()
            : timeZone.GetUtcOffset(midnight);
}

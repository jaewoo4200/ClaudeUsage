namespace ClaudeUsage.Core.Models;

/// <summary>The computer's calendar day, which decides what "today" means everywhere in the app.</summary>
public static class LocalDay
{
    public static DateOnly Of(DateTimeOffset instant, TimeZoneInfo? timeZone = null) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone ?? TimeZoneInfo.Local).DateTime);
}

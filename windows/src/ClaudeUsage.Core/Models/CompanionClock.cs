namespace ClaudeUsage.Core.Models;

/// <summary>
/// The clock of the companions that change pose in steps. Poses are read at whole multiples of the
/// interval, counted from the start of 2001, so every surface shows the same pose.
/// </summary>
public static class CompanionClock
{
    private static readonly DateTimeOffset Reference = new(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static double SecondsSinceReference(DateTimeOffset now) => (now - Reference).TotalSeconds;

    public static double PoseTime(DateTimeOffset now, TimeSpan interval) =>
        Tick(now, interval) * interval.TotalSeconds;

    /// <summary>
    /// The wait until the middle of the next step. Aiming at the middle keeps a slightly early or
    /// late timer from showing a step twice or skipping one.
    /// </summary>
    public static TimeSpan UntilNextPose(DateTimeOffset now, TimeSpan interval) => TimeSpan.FromSeconds(
        (Tick(now, interval) + 1.5) * interval.TotalSeconds - SecondsSinceReference(now));

    private static double Tick(DateTimeOffset now, TimeSpan interval) =>
        Math.Truncate(SecondsSinceReference(now) / interval.TotalSeconds);
}

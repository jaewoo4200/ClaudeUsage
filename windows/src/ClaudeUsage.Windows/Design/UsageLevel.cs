namespace ClaudeUsage.Windows.Design;

public enum UsageLevel
{
    Ok,
    Warning,
    Danger,
}

public static class UsageLevels
{
    public const double WarningThreshold = 70;
    public const double DangerThreshold = 90;

    /// <summary>Uses the unrounded value: 69.6 shows as 70% and is still <see cref="UsageLevel.Ok"/>.</summary>
    public static UsageLevel Of(double utilization) => utilization switch
    {
        >= DangerThreshold => UsageLevel.Danger,
        >= WarningThreshold => UsageLevel.Warning,
        _ => UsageLevel.Ok,
    };
}

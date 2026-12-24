using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>Everything a companion reacts to. The view model replaces it as a whole.</summary>
internal sealed record CompanionInputs
{
    public CompanionKind Kind { get; init; } = CompanionKind.Mimo;

    public MimoSensitivity Sensitivity { get; init; } = MimoSensitivity.Balanced;

    public MimoAnimationMode AnimationMode { get; init; } = MimoAnimationMode.Automatic;

    public bool ReducedMotion { get; init; }

    public bool IsEnabled { get; init; } = true;

    public bool IsWidgetVisible { get; init; } = true;

    public AppLanguage Language { get; init; } = AppLanguage.Korean;

    public UsageHistorySnapshot Snapshot { get; init; } = new();

    public UsageTrend Trend { get; init; } = UsageTrend.Empty;

    /// <summary>Decides whose turn it is among the messages.</summary>
    public DateTimeOffset Now { get; init; }

    public static CompanionInputs From(UsageStore store, Func<UsageTrend> trend)
    {
        var settings = store.Settings;
        return new CompanionInputs
        {
            Kind = settings.SelectedCompanion,
            Sensitivity = settings.CompanionSensitivity,
            AnimationMode = settings.CompanionAnimationMode,
            ReducedMotion = settings.ReducedMotion,
            IsEnabled = settings.CompanionEnabled,
            IsWidgetVisible = settings.FloatingWidgetVisible,
            Language = settings.Language,
            Snapshot = store.HistorySnapshot(),
            Trend = settings.UsageHistoryEnabled ? trend() : UsageTrend.Empty,
            Now = store.Now,
        };
    }
}

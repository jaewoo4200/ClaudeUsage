using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>What a companion shows for some inputs.</summary>
internal sealed record CompanionPresentation(
    PetMood Mood,
    string MoodTitle,
    string Message,
    string SummaryDetail,
    string WidgetDetail)
{
    public static CompanionPresentation From(CompanionInputs inputs)
    {
        var mood = PetMoodResolver.Resolve(inputs.Snapshot, inputs.Trend, inputs.Sensitivity);
        var detail = CompanionText.Detail(inputs.Snapshot.Pressure, inputs.Trend);
        return new CompanionPresentation(
            mood,
            L10n.T(CompanionText.TitleKey(mood), inputs.Language),
            CompanionText.InTheNameOf(
                inputs.Kind,
                L10n.T(CompanionText.MessageKey(mood, inputs.Now), inputs.Language)),
            DetailText(detail, isShort: false, inputs.Language),
            DetailText(detail, isShort: true, inputs.Language));
    }

    private static string DetailText(CompanionDetail detail, bool isShort, AppLanguage language)
    {
        var format = isShort ? "short_format" : "format";
        return detail.Kind switch
        {
            CompanionDetailKind.Tokens =>
                L10n.Format($"pet_recent_tokens_{format}", language, detail.Tokens),
            CompanionDetailKind.Rate => L10n.Format($"pet_recent_rate_{format}", language, detail.Value),
            CompanionDetailKind.Pressure => L10n.Format($"pet_pressure_{format}", language, detail.Value),
            _ => L10n.T("pet_waiting_detail", language),
        };
    }
}

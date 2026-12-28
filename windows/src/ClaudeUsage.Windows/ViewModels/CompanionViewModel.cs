using System.ComponentModel;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

public sealed record CompanionOption(CompanionKind Kind, string Id, string DisplayName, string Description);

/// <summary>
/// The mood, words and settings of the companion, for the dropdown, the widgets and the settings
/// window. It follows the usage store and the settings, so nothing has to push values into it.
/// </summary>
public sealed class CompanionViewModel : INotifyPropertyChanged, IDisposable
{
    // The store itself announces settings that change its readings, such as the language.
    private static readonly HashSet<string> OwnSettings = new(StringComparer.Ordinal)
    {
        nameof(AppSettings.CompanionEnabled),
        nameof(AppSettings.SelectedCompanion),
        nameof(AppSettings.CompanionSensitivity),
        nameof(AppSettings.CompanionAnimationMode),
        nameof(AppSettings.ReducedMotion),
        nameof(AppSettings.FloatingWidgetVisible),
    };

    private static readonly (string Name, Func<CompanionViewModel, object?> Read)[] Observed =
    [
        (nameof(ShowCompanion), model => model.ShowCompanion),
        (nameof(SelectedCompanion), model => model.SelectedCompanion),
        (nameof(SelectedCompanionName), model => model.SelectedCompanionName),
        (nameof(Sensitivity), model => model.Sensitivity),
        (nameof(AnimationMode), model => model.AnimationMode),
        (nameof(ReducedMotion), model => model.ReducedMotion),
        (nameof(IsWidgetMotionAllowed), model => model.IsWidgetMotionAllowed),
        (nameof(Language), model => model.Language),
        (nameof(CompanionOptions), model => model.Language),
        (nameof(Snapshot), model => model.Snapshot),
        (nameof(Trend), model => model.Trend),
        (nameof(TrendPoints), model => model.TrendPoints),
        (nameof(Pressure), model => model.Pressure),
        (nameof(RemainingText), model => model.RemainingText),
        (nameof(Mood), model => model.Mood),
        (nameof(MoodTitle), model => model.MoodTitle),
        (nameof(BubbleText), model => model.BubbleText),
        (nameof(SummaryDetailText), model => model.SummaryDetailText),
        (nameof(DetailText), model => model.DetailText),
        (nameof(AccessibilityLabel), model => model.AccessibilityLabel),
    ];

    private readonly UsageStore _store;
    private readonly Func<UsageTrend> _trend;
    private CompanionInputs _inputs;
    private CompanionPresentation _presentation;

    /// <param name="store">Supplies the readings, the settings and the clock.</param>
    /// <param name="trend">
    /// The trend of the visible providers. It is asked again whenever the store reports a change,
    /// and never while usage history is off.
    /// </param>
    public CompanionViewModel(UsageStore store, Func<UsageTrend> trend)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _trend = trend ?? throw new ArgumentNullException(nameof(trend));
        _inputs = CompanionInputs.From(store, trend);
        _presentation = CompanionPresentation.From(_inputs);
        _store.Changed += OnStoreChanged;
        _store.Settings.PropertyChanged += OnSettingsChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool ShowCompanion => _inputs.IsEnabled;

    public CompanionKind SelectedCompanion => _inputs.Kind;

    public MimoSensitivity Sensitivity => _inputs.Sensitivity;

    public MimoAnimationMode AnimationMode => _inputs.AnimationMode;

    public bool ReducedMotion => _inputs.ReducedMotion;

    public AppLanguage Language => _inputs.Language;

    public string SelectedCompanionName => SelectedCompanion.DisplayName();

    /// <summary>False while the floating widget is switched off. The dropdown ignores it.</summary>
    public bool IsWidgetMotionAllowed => _inputs.IsWidgetVisible;

    public UsageHistorySnapshot Snapshot => _inputs.Snapshot;

    public UsageTrend Trend => _inputs.Trend;

    public IReadOnlyList<double> TrendPoints => _inputs.Trend.Points;

    /// <summary>The highest usage of the visible providers in percent, 0 without a reading.</summary>
    public double Pressure => _inputs.Snapshot.Pressure ?? 0;

    public string RemainingText => _inputs.Snapshot.Pressure is { } pressure
        ? $"{Math.Max(0, 100 - pressure):0}%"
        : "-";

    public PetMood Mood => _presentation.Mood;

    public string MoodTitle => _presentation.MoodTitle;

    public string BubbleText => _presentation.Message;

    /// <summary>The small line of the dropdown.</summary>
    public string SummaryDetailText => _presentation.SummaryDetail;

    /// <summary>The shorter small line of the widgets.</summary>
    public string DetailText => _presentation.WidgetDetail;

    public string AccessibilityLabel => $"{SelectedCompanionName}, {MoodTitle}, {BubbleText}";

    public IReadOnlyList<CompanionOption> CompanionOptions =>
    [
        .. Enum.GetValues<CompanionKind>().Select(kind => new CompanionOption(
            kind,
            kind.Id(),
            kind.DisplayName(),
            L10n.T($"companion_{kind.Id()}_desc", Language))),
    ];

    /// <summary>
    /// Reads everything again. Call it when a surface appears: the message depends on the time and
    /// no reading may have changed since.
    /// </summary>
    public void Refresh() => Apply(CompanionInputs.From(_store, _trend));

    public void Dispose()
    {
        _store.Changed -= OnStoreChanged;
        _store.Settings.PropertyChanged -= OnSettingsChanged;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Refresh();

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null || OwnSettings.Contains(e.PropertyName))
        {
            Refresh();
        }
    }

    private void Apply(CompanionInputs inputs)
    {
        var before = Observed.Select(property => property.Read(this)).ToArray();
        _inputs = inputs;
        _presentation = CompanionPresentation.From(inputs);
        foreach (var (property, old) in Observed.Zip(before))
        {
            if (!IsSame(old, property.Read(this)))
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property.Name));
            }
        }
    }

    // A trend is computed anew for every reading. Equal points must not redraw the sparkline.
    private static bool IsSame(object? before, object? after) =>
        before is IReadOnlyList<double> oldPoints && after is IReadOnlyList<double> newPoints
            ? oldPoints.SequenceEqual(newPoints)
            : Equals(before, after);
}

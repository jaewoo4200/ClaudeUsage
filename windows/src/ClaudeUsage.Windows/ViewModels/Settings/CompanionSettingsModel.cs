using System.ComponentModel;
using System.Windows.Threading;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>The "Companion" card, with the usage history that feeds its mood.</summary>
public sealed class CompanionSettingsModel : SettingsCardModel
{
    private readonly UsageHistoryStore _history;
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    public CompanionSettingsModel(SurfaceContext context, UsageHistoryStore history)
        : base((context ?? throw new ArgumentNullException(nameof(context))).Settings)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        Actions = context.Actions;
        Companion = context.Companion;
        Characters =
        [
            .. Enum.GetValues<CompanionKind>().Select(kind => new SettingsChoice<CompanionKind>(
                kind,
                Settings,
                _ => kind.DisplayName(),
                language => L10n.T($"companion_{kind.Id()}_desc", language))),
        ];
        Sensitivities = SettingsChoices.All<MimoSensitivity>(Settings, SensitivityKey);
        AnimationModes = SettingsChoices.All<MimoAnimationMode>(Settings, AnimationKey);
        _history.Changed += OnHistoryChanged;
    }

    public IAppActions Actions { get; }

    /// <summary>The live mood for the pictures.</summary>
    public CompanionViewModel Companion { get; }

    public IReadOnlyList<SettingsChoice<CompanionKind>> Characters { get; }

    public IReadOnlyList<SettingsChoice<MimoSensitivity>> Sensitivities { get; }

    public IReadOnlyList<SettingsChoice<MimoAnimationMode>> AnimationModes { get; }

    public string SelectedName => Settings.SelectedCompanion.DisplayName();

    public string SelectedDescription => Text($"companion_{Settings.SelectedCompanion.Id()}_desc");

    public string SensitivityDescription
    {
        get
        {
            var thresholds = Settings.CompanionSensitivity.Thresholds();
            return L10n.Format(
                "mimo_sensitivity_threshold_format",
                Settings.Language,
                thresholds.FocusedPressure,
                thresholds.FocusedBurnRate);
        }
    }

    public bool HasHistorySamples => _history.HasSamples;

    protected override void OnChanged()
    {
        foreach (var character in Characters)
        {
            character.NotifyLanguageChanged();
        }

        foreach (var sensitivity in Sensitivities)
        {
            sensitivity.NotifyLanguageChanged();
        }

        foreach (var mode in AnimationModes)
        {
            mode.NotifyLanguageChanged();
        }

        base.OnChanged();
    }

    protected override void Unsubscribe() => _history.Changed -= OnHistoryChanged;

    private static string SensitivityKey(MimoSensitivity sensitivity) => sensitivity switch
    {
        MimoSensitivity.Responsive => "mimo_sensitivity_responsive",
        MimoSensitivity.Balanced => "mimo_sensitivity_balanced",
        MimoSensitivity.Relaxed => "mimo_sensitivity_relaxed",
        _ => throw new ArgumentOutOfRangeException(nameof(sensitivity), sensitivity, null),
    };

    private static string AnimationKey(MimoAnimationMode mode) => mode switch
    {
        MimoAnimationMode.Automatic => "mimo_animation_auto",
        MimoAnimationMode.Lively => "mimo_animation_lively",
        MimoAnimationMode.Still => "mimo_animation_still",
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
    };

    /// <summary>The store may report from the thread that wrote the file.</summary>
    private void OnHistoryChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.CheckAccess())
        {
            OnChanged();
            return;
        }

        _ = _dispatcher.BeginInvoke(() =>
        {
            if (!IsDisposed)
            {
                OnChanged();
            }
        });
    }
}

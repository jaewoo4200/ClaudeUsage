using System.ComponentModel;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels.Settings;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// The settings window: its header, the three plain pickers and one model per card. Controls write
/// into <see cref="SettingsCardModel.Settings"/>, which saves itself, so a change made in the tray,
/// the dropdown or a widget shows here at once and the other way round.
/// </summary>
public sealed class SettingsViewModel : SettingsCardModel
{
    private readonly SettingsAutoSave _autoSave;

    public SettingsViewModel(SurfaceContext context, SettingsWindowServices services)
        : base((context ?? throw new ArgumentNullException(nameof(context))).Settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        _autoSave = context.AutoSave;
        Themes = SettingsChoices.All<ThemeKind>(Settings, ThemeKey, theme => $"{ThemeKey(theme)}_sub");
        Appearances = SettingsChoices.All<AppearanceMode>(Settings, AppearanceKey);
        Languages =
        [
            new(AppLanguage.Korean, Settings, static _ => "한국어"),
            new(AppLanguage.English, Settings, static _ => "English"),
        ];
        Widget = new WidgetSettingsModel(Settings);
        Companion = new CompanionSettingsModel(context, services.History);
        Notifications = new NotificationSettingsModel(context, services);
        Services = new ServiceSettingsModel(Settings);
        Accounts = new AccountSettingsModel(context);
        _autoSave.PropertyChanged += OnAutoSaveChanged;
    }

    public string VersionText => $"v{AppVersion.Current} · {Text("settings_title")}";

    /// <summary>True while the last change could not be written to the disk.</summary>
    public bool HasSaveError => _autoSave.HasError;

    public IReadOnlyList<SettingsChoice<ThemeKind>> Themes { get; }

    public IReadOnlyList<SettingsChoice<AppearanceMode>> Appearances { get; }

    public IReadOnlyList<SettingsChoice<AppLanguage>> Languages { get; }

    public WidgetSettingsModel Widget { get; }

    public CompanionSettingsModel Companion { get; }

    public NotificationSettingsModel Notifications { get; }

    public ServiceSettingsModel Services { get; }

    public AccountSettingsModel Accounts { get; }

    protected override void OnChanged()
    {
        foreach (var theme in Themes)
        {
            theme.NotifyLanguageChanged();
        }

        foreach (var appearance in Appearances)
        {
            appearance.NotifyLanguageChanged();
        }

        base.OnChanged();
    }

    protected override void Unsubscribe()
    {
        _autoSave.PropertyChanged -= OnAutoSaveChanged;
        Widget.Dispose();
        Companion.Dispose();
        Notifications.Dispose();
        Services.Dispose();
        Accounts.Dispose();
    }

    private static string ThemeKey(ThemeKind theme) => theme switch
    {
        ThemeKind.Daangn => "theme_daangn",
        ThemeKind.Toss => "theme_toss",
        ThemeKind.Hybrid => "theme_hybrid",
        ThemeKind.Donut => "theme_donut",
        ThemeKind.Halo => "theme_halo",
        ThemeKind.Aura => "theme_aura",
        _ => throw new ArgumentOutOfRangeException(nameof(theme), theme, null),
    };

    private static string AppearanceKey(AppearanceMode appearance) => appearance switch
    {
        AppearanceMode.System => "appearance_auto",
        AppearanceMode.Light => "appearance_light",
        AppearanceMode.Dark => "appearance_dark",
        _ => throw new ArgumentOutOfRangeException(nameof(appearance), appearance, null),
    };

    private void OnAutoSaveChanged(object? sender, PropertyChangedEventArgs e) => OnChanged();
}

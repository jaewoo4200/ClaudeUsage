using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

public enum AppearanceMode
{
    System,
    Light,
    Dark,
}

public enum WidgetLayoutMode
{
    Stacked,
    Horizontal,
    Paged,
    Separate,
}

public enum ThemeKind
{
    Daangn,
    Toss,
    Hybrid,
    Donut,
    Halo,
    Aura,
}

public static class ThemeKindExtensions
{
    /// <summary>The three original looks. The others draw the 1.7.0 gauges.</summary>
    public static bool IsLegacy(this ThemeKind theme) =>
        theme is ThemeKind.Daangn or ThemeKind.Toss or ThemeKind.Hybrid;
}

public enum AppLanguage
{
    Korean,
    English,
}

public static class WidgetPositionKeys
{
    public const string Combined = "combined";
    public const string Claude = "claude";
    public const string Codex = "codex";
    public const string Gemini = "gemini";

    public static string For(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => Claude,
        UsageProvider.Codex => Codex,
        UsageProvider.Gemini => Gemini,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };
}

/// <summary>
/// A widget position in Win32 physical screen pixels. Physical coordinates avoid
/// ambiguity when monitors use different DPI scales. The window clamps the value
/// to the saved monitor's current work area before using it.
/// </summary>
public sealed class WidgetWindowPosition
{
    public int Left { get; set; }

    public int Top { get; set; }

    public string? MonitorDeviceName { get; set; }
}

public sealed class AppSettings : INotifyPropertyChanged
{
    public const int CurrentSchemaVersion = 4;

    private int _schemaVersion = CurrentSchemaVersion;
    private string? _codexExecutablePath;
    private bool _showCodexSpark;
    private bool _keepFlyoutOpen;
    private bool _widgetAlwaysOnTop = true;
    private bool _companionEnabled = true;
    private CompanionKind _selectedCompanion = CompanionKind.Mimo;
    private MimoSensitivity _companionSensitivity = MimoSensitivity.Balanced;
    private MimoAnimationMode _companionAnimationMode = MimoAnimationMode.Automatic;
    private bool _reducedMotion;
    private bool _usageHistoryEnabled;
    private WidgetLayoutMode _widgetLayout = WidgetLayoutMode.Stacked;
    private bool _separateClaudeWidgetEnabled = true;
    private bool _separateCodexWidgetEnabled = true;
    private bool _separateGeminiWidgetEnabled = true;
    private bool _claudeVisible = true;
    private bool _codexVisible = true;
    private bool _geminiVisible;
    private bool _widgetBreakdownPinned;
    private bool _usageAlertsEnabled;
    private bool _resetAlertsEnabled;
    private bool _connectionAlertsEnabled;
    private bool _automaticUpdateChecks;
    private DateTimeOffset? _updateLastAttempt;
    private string? _updatePromptedVersion;
    private ThemeKind _theme = ThemeKind.Daangn;
    private AppearanceMode _appearance = AppearanceMode.System;
    private AppLanguage _language = DefaultLanguage();
    private bool _floatingWidgetVisible;
    private bool _startWithWindows;
    private Dictionary<string, WidgetWindowPosition> _widgetPositions =
        new(StringComparer.OrdinalIgnoreCase);

    public event PropertyChangedEventHandler? PropertyChanged;

    public int SchemaVersion
    {
        get => _schemaVersion;
        set => SetField(ref _schemaVersion, value);
    }

    public string? CodexExecutablePath
    {
        get => _codexExecutablePath;
        set => SetField(ref _codexExecutablePath, value);
    }

    public bool ShowCodexSpark
    {
        get => _showCodexSpark;
        set => SetField(ref _showCodexSpark, value);
    }

    public bool KeepFlyoutOpen
    {
        get => _keepFlyoutOpen;
        set => SetField(ref _keepFlyoutOpen, value);
    }

    public bool WidgetAlwaysOnTop
    {
        get => _widgetAlwaysOnTop;
        set => SetField(ref _widgetAlwaysOnTop, value);
    }

    public bool CompanionEnabled
    {
        get => _companionEnabled;
        set => SetField(ref _companionEnabled, value);
    }

    public CompanionKind SelectedCompanion
    {
        get => _selectedCompanion;
        set => SetField(ref _selectedCompanion, value);
    }

    public MimoSensitivity CompanionSensitivity
    {
        get => _companionSensitivity;
        set => SetField(ref _companionSensitivity, value);
    }

    public MimoAnimationMode CompanionAnimationMode
    {
        get => _companionAnimationMode;
        set => SetField(ref _companionAnimationMode, value);
    }

    public bool ReducedMotion
    {
        get => _reducedMotion;
        set => SetField(ref _reducedMotion, value);
    }

    public bool UsageHistoryEnabled
    {
        get => _usageHistoryEnabled;
        set => SetField(ref _usageHistoryEnabled, value);
    }

    /// <summary>
    /// True when the settings file could not be read, so these are only defaults. They apply to
    /// this run and are not saved, because the file may still hold what the user chose.
    /// </summary>
    internal bool StandsInForUnreadFile { get; init; }

    /// <summary>
    /// Read from files written before schema 4, where Claude could only be turned off as a
    /// whole. <see cref="Normalize"/> turns it into <see cref="ClaudeVisible"/> and drops it.
    /// </summary>
    [JsonPropertyName("claudeCloudEnabled")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LegacyClaudeCloudEnabled { get; set; }

    public WidgetLayoutMode WidgetLayout
    {
        get => _widgetLayout;
        set => SetField(ref _widgetLayout, value);
    }

    public bool SeparateClaudeWidgetEnabled
    {
        get => _separateClaudeWidgetEnabled;
        set => SetField(ref _separateClaudeWidgetEnabled, value);
    }

    public bool SeparateCodexWidgetEnabled
    {
        get => _separateCodexWidgetEnabled;
        set => SetField(ref _separateCodexWidgetEnabled, value);
    }

    public bool SeparateGeminiWidgetEnabled
    {
        get => _separateGeminiWidgetEnabled;
        set => SetField(ref _separateGeminiWidgetEnabled, value);
    }

    /// <summary>
    /// A hidden provider is not fetched, drawn, summed or alerted on. Use
    /// <see cref="SetProviderVisible"/> from the UI: it keeps at least one provider on.
    /// </summary>
    public bool ClaudeVisible
    {
        get => _claudeVisible;
        set => SetVisibility(ref _claudeVisible, value);
    }

    public bool CodexVisible
    {
        get => _codexVisible;
        set => SetVisibility(ref _codexVisible, value);
    }

    public bool GeminiVisible
    {
        get => _geminiVisible;
        set => SetVisibility(ref _geminiVisible, value);
    }

    public bool WidgetBreakdownPinned
    {
        get => _widgetBreakdownPinned;
        set => SetField(ref _widgetBreakdownPinned, value);
    }

    public bool UsageAlertsEnabled
    {
        get => _usageAlertsEnabled;
        set => SetField(ref _usageAlertsEnabled, value);
    }

    public bool ResetAlertsEnabled
    {
        get => _resetAlertsEnabled;
        set => SetField(ref _resetAlertsEnabled, value);
    }

    public bool ConnectionAlertsEnabled
    {
        get => _connectionAlertsEnabled;
        set => SetField(ref _connectionAlertsEnabled, value);
    }

    public bool AutomaticUpdateChecks
    {
        get => _automaticUpdateChecks;
        set => SetField(ref _automaticUpdateChecks, value);
    }

    /// <summary>When the last update check started, successful or not.</summary>
    public DateTimeOffset? UpdateLastAttempt
    {
        get => _updateLastAttempt;
        set => SetField(ref _updateLastAttempt, value);
    }

    /// <summary>The release tag the user was already told about.</summary>
    public string? UpdatePromptedVersion
    {
        get => _updatePromptedVersion;
        set => SetField(ref _updatePromptedVersion, value);
    }

    public ThemeKind Theme
    {
        get => _theme;
        set => SetField(ref _theme, value);
    }

    public AppearanceMode Appearance
    {
        get => _appearance;
        set => SetField(ref _appearance, value);
    }

    public AppLanguage Language
    {
        get => _language;
        set => SetField(ref _language, value);
    }

    public bool FloatingWidgetVisible
    {
        get => _floatingWidgetVisible;
        set => SetField(ref _floatingWidgetVisible, value);
    }

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set => SetField(ref _startWithWindows, value);
    }

    public Dictionary<string, WidgetWindowPosition> WidgetPositions
    {
        get => _widgetPositions;
        set => SetField(
            ref _widgetPositions,
            value is null
                ? new Dictionary<string, WidgetWindowPosition>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, WidgetWindowPosition>(value, StringComparer.OrdinalIgnoreCase));
    }

    [JsonIgnore]
    public bool UsesSeparateWindows => WidgetLayout == WidgetLayoutMode.Separate;

    /// <summary>Visible providers in the fixed order Claude, Codex, Gemini.</summary>
    [JsonIgnore]
    public IReadOnlyList<UsageProvider> VisibleProviders =>
        Array.AsReadOnly(Enum.GetValues<UsageProvider>().Where(IsProviderVisible).ToArray());

    /// <summary>The visible provider when there is exactly one; otherwise null.</summary>
    [JsonIgnore]
    public UsageProvider? OnlyVisibleProvider =>
        VisibleProviders is [var only] ? only : null;

    public bool IsProviderVisible(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => ClaudeVisible,
        UsageProvider.Codex => CodexVisible,
        UsageProvider.Gemini => GeminiVisible,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <returns>False when the change was refused because it would hide the last provider.</returns>
    public bool SetProviderVisible(UsageProvider provider, bool visible)
    {
        if (!visible && OnlyVisibleProvider == provider)
        {
            return false;
        }

        switch (provider)
        {
            case UsageProvider.Claude:
                ClaudeVisible = visible;
                break;
            case UsageProvider.Codex:
                CodexVisible = visible;
                break;
            case UsageProvider.Gemini:
                GeminiVisible = visible;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(provider), provider, null);
        }

        return true;
    }

    public bool IsSeparateWidgetEnabled(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => SeparateClaudeWidgetEnabled,
        UsageProvider.Codex => SeparateCodexWidgetEnabled,
        UsageProvider.Gemini => SeparateGeminiWidgetEnabled,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>
    /// Repairs what a settings file may contain. Only for settings that were just read: it can
    /// undo choices the user may make while the app runs.
    /// </summary>
    internal void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        CodexExecutablePath = string.IsNullOrWhiteSpace(CodexExecutablePath)
            ? null
            : CodexExecutablePath.Trim();

        if (!Enum.IsDefined(Appearance))
        {
            Appearance = AppearanceMode.System;
        }

        if (!Enum.IsDefined(WidgetLayout))
        {
            WidgetLayout = WidgetLayoutMode.Stacked;
        }

        if (!Enum.IsDefined(Theme))
        {
            Theme = ThemeKind.Daangn;
        }

        if (!Enum.IsDefined(Language))
        {
            Language = DefaultLanguage();
        }

        if (!Enum.IsDefined(SelectedCompanion))
        {
            SelectedCompanion = CompanionKind.Mimo;
        }

        if (!Enum.IsDefined(CompanionSensitivity))
        {
            CompanionSensitivity = MimoSensitivity.Balanced;
        }

        if (!Enum.IsDefined(CompanionAnimationMode))
        {
            CompanionAnimationMode = MimoAnimationMode.Automatic;
        }

        if (LegacyClaudeCloudEnabled == false)
        {
            ClaudeVisible = false;
        }

        LegacyClaudeCloudEnabled = null;

        // At least one provider stays on, as on macOS.
        if (VisibleProviders.Count == 0)
        {
            ClaudeVisible = true;
            CodexVisible = true;
        }

        // As on macOS, a new start brings Claude's widget back when it and Codex's are both off.
        if (!SeparateClaudeWidgetEnabled && !SeparateCodexWidgetEnabled)
        {
            SeparateClaudeWidgetEnabled = true;
        }
    }

    private void SetVisibility(
        ref bool field,
        bool value,
        [CallerMemberName] string? propertyName = null)
    {
        if (!SetField(ref field, value, propertyName))
        {
            return;
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(VisibleProviders)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(OnlyVisibleProvider)));
    }

    private static AppLanguage DefaultLanguage() =>
        CultureInfo.CurrentUICulture.Name.StartsWith("ko", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.Korean
            : AppLanguage.English;

    private bool SetField<T>(
        ref T field,
        T value,
        [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        if (propertyName == nameof(WidgetLayout))
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UsesSeparateWindows)));
        }

        return true;
    }
}

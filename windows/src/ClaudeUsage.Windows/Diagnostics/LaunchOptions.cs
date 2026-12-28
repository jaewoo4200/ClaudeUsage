using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Diagnostics;

public enum LaunchMode
{
    Normal,
    FlyoutScreenshot,
    SettingsScreenshot,
    HistoryScreenshot,
    WidgetScreenshot,

    /// <summary>Opens every window once, writes the result to a file and exits.</summary>
    RuntimeSmoke,
}

/// <summary>
/// Command-line options. Every mode except <see cref="LaunchMode.Normal"/> shows invented data and
/// must not touch the network, saved settings, the registry or stored sessions.
/// </summary>
public sealed class LaunchOptions
{
    private static readonly (string Argument, LaunchMode Mode)[] Modes =
    [
        ("--runtime-smoke", LaunchMode.RuntimeSmoke),
        ("--screenshot-widget", LaunchMode.WidgetScreenshot),
        ("--screenshot-settings", LaunchMode.SettingsScreenshot),
        ("--screenshot-history", LaunchMode.HistoryScreenshot),
        ("--screenshot", LaunchMode.FlyoutScreenshot),
    ];

    private readonly IReadOnlyList<string> _arguments;

    private LaunchOptions(IReadOnlyList<string> arguments)
    {
        _arguments = arguments;
        Mode = Modes.FirstOrDefault(entry => Has(entry.Argument)).Mode;
        StartsInBackground = Has("--background");
        ForcesMotion = Mode == LaunchMode.WidgetScreenshot && Has("--force-motion");
        RuntimeSmokeResultPath = Value("runtime-smoke-result");
        ScreenshotPath = Mode is LaunchMode.Normal or LaunchMode.RuntimeSmoke ? null : Value("output");
    }

    public LaunchMode Mode { get; }

    public bool IsDiagnostic => Mode != LaunchMode.Normal;

    /// <summary>Start without opening the dropdown, as at Windows sign-in.</summary>
    public bool StartsInBackground { get; }

    public bool ForcesMotion { get; }

    public string? RuntimeSmokeResultPath { get; }

    /// <summary>
    /// With a screenshot mode: the PNG file to write. The windows stay invisible and the app ends
    /// afterwards. Without it they stay open for a person to look at.
    /// </summary>
    public string? ScreenshotPath { get; }

    public static LaunchOptions Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return new LaunchOptions(arguments);
    }

    /// <summary>
    /// The settings a diagnostic mode starts with: the defaults and what the command line asks for,
    /// never what the user saved.
    /// </summary>
    public AppSettings CreateDiagnosticSettings()
    {
        var settings = new AppSettings();
        settings.Theme = Read("theme", settings.Theme);
        settings.Appearance = Read("appearance", settings.Appearance);
        settings.Language = Read("language", settings.Language);
        settings.WidgetLayout = Read("layout", settings.WidgetLayout);
        settings.SelectedCompanion = Read<CompanionKind>("companion", settings.SelectedCompanion);
        settings.ClaudeVisible = ReadSwitch("claude", settings.ClaudeVisible);
        settings.CodexVisible = ReadSwitch("codex", settings.CodexVisible);
        settings.GeminiVisible = ReadSwitch("gemini", settings.GeminiVisible);
        settings.WidgetBreakdownPinned = ReadSwitch("breakdown", settings.WidgetBreakdownPinned);
        settings.UsageHistoryEnabled = ReadSwitch("history", fallback: true);
        return settings;
    }

    private bool Has(string argument) => _arguments.Contains(argument, StringComparer.OrdinalIgnoreCase);

    private string? Value(string name)
    {
        var prefix = $"--{name}=";
        return _arguments.FirstOrDefault(argument =>
            argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))?[prefix.Length..];
    }

    private TEnum Read<TEnum>(string name, TEnum fallback)
        where TEnum : struct, Enum =>
        Enum.TryParse<TEnum>(Value(name), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : fallback;

    private bool ReadSwitch(string name, bool fallback) => Value(name)?.ToLowerInvariant() switch
    {
        "on" => true,
        "off" => false,
        _ => fallback,
    };
}

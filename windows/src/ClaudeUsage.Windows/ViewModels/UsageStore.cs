using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// The single source of truth for provider readings, ported from the state half of the macOS
/// <c>UsageViewModel</c>. It never fetches: <see cref="UsageRefresher"/> writes here on the UI
/// thread and every surface reads from here.
/// </summary>
/// <remarks>
/// Property names raise <see cref="PropertyChanged"/> as usual. Surfaces that rebuild a whole
/// view can listen to <see cref="Changed"/>, which also fires when a setting that affects the
/// readings (language, provider visibility, Spark limits, history) changes.
/// </remarks>
public sealed class UsageStore : INotifyPropertyChanged, IDisposable
{
    public const string UnknownValue = "—";
    private const string LoadingValue = "…";
    private const string FailedValue = "!";

    private static readonly HashSet<string> RelevantSettings = new(StringComparer.Ordinal)
    {
        nameof(AppSettings.Language),
        nameof(AppSettings.VisibleProviders),
        nameof(AppSettings.ShowCodexSpark),
        nameof(AppSettings.UsageHistoryEnabled),
    };

    private readonly AppSettings _settings;
    private readonly TimeProvider _time;
    private ProviderState<ClaudeAccountSnapshot> _claude = ProviderState<ClaudeAccountSnapshot>.Loading;
    private ProviderState<OpenAIUsageData> _codex = ProviderState<OpenAIUsageData>.Loading;
    private ProviderState<GeminiUsageData> _gemini = ProviderState<GeminiUsageData>.NeedsLogin;
    private DateTimeOffset? _claudeUpdatedAt;
    private DateTimeOffset? _codexUpdatedAt;
    private DateTimeOffset? _geminiUpdatedAt;
    private ClaudeLocalTokenUsage? _claudeLocalTokens;
    private TokenCostEstimate? _codexLocalCost;
    private bool _isRefreshing;

    public UsageStore(AppSettings settings, TimeProvider? time = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _time = time ?? TimeProvider.System;
        _settings.PropertyChanged += OnSettingsChanged;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after any reading or relevant setting changed.</summary>
    public event EventHandler? Changed;

    public AppSettings Settings => _settings;

    public DateTimeOffset Now => _time.GetLocalNow();

    private DateOnly Today => LocalDay.Of(Now, _time.LocalTimeZone);

    public ProviderState<ClaudeAccountSnapshot> Claude
    {
        get => _claude;
        set => Set(ref _claude, value ?? throw new ArgumentNullException(nameof(value)));
    }

    public ProviderState<OpenAIUsageData> Codex
    {
        get => _codex;
        set => Set(ref _codex, value ?? throw new ArgumentNullException(nameof(value)));
    }

    public ProviderState<GeminiUsageData> Gemini
    {
        get => _gemini;
        set => Set(ref _gemini, value ?? throw new ArgumentNullException(nameof(value)));
    }

    public DateTimeOffset? ClaudeUpdatedAt
    {
        get => _claudeUpdatedAt;
        set => Set(ref _claudeUpdatedAt, value);
    }

    public DateTimeOffset? CodexUpdatedAt
    {
        get => _codexUpdatedAt;
        set => Set(ref _codexUpdatedAt, value);
    }

    public DateTimeOffset? GeminiUpdatedAt
    {
        get => _geminiUpdatedAt;
        set => Set(ref _geminiUpdatedAt, value);
    }

    /// <summary>The raw scan result. Read <see cref="ClaudeTokensToday"/> for a day-checked count.</summary>
    public ClaudeLocalTokenUsage? ClaudeLocalTokens
    {
        get => _claudeLocalTokens;
        set => Set(ref _claudeLocalTokens, value);
    }

    public TokenCostEstimate? CodexLocalCost
    {
        get => _codexLocalCost;
        set => Set(ref _codexLocalCost, value);
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => Set(ref _isRefreshing, value);
    }

    public long? ClaudeTokensToday => _claudeLocalTokens?.TokensOn(Now, _time.LocalTimeZone);

    /// <summary>What the Claude Code logs would cost at API rates. Null once the local day is over.</summary>
    public TokenCostEstimate? ClaudeCostToday =>
        _claudeLocalTokens?.EstimatedCost?.Current(Now, _time.LocalTimeZone);

    /// <summary>What the Codex logs would cost at API rates. Null once the local day is over.</summary>
    public TokenCostEstimate? CodexCostToday => _codexLocalCost?.Current(Now, _time.LocalTimeZone);

    /// <summary>Null when the account sent no breakdown or an empty one.</summary>
    public ClaudeUsageBreakdown? ClaudeWeeklyBreakdown =>
        Claude.Usage?.Usage.SevenDayBreakdown is { Rows.Count: > 0 } breakdown ? breakdown : null;

    public IReadOnlyList<UsageDisplayMetric> MetricsFor(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => UsageDisplayMetrics.ForClaude(Claude.Usage?.Usage, _settings.Language),
        UsageProvider.Codex => UsageDisplayMetrics.ForCodex(
            Codex.Usage,
            _settings.Language,
            _settings.ShowCodexSpark,
            CodexUpdatedAt ?? Now),
        UsageProvider.Gemini => UsageDisplayMetrics.ForGemini(Gemini.Usage, _settings.Language),
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    public ProviderStatus StatusOf(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => Claude.Status,
        UsageProvider.Codex => Codex.Status,
        UsageProvider.Gemini => Gemini.Status,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    public string? ErrorTextOf(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => Claude.Message?.Text(_settings.Language),
        UsageProvider.Codex => Codex.Message?.Text(_settings.Language),
        UsageProvider.Gemini => Gemini.Message?.Text(_settings.Language),
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    /// <summary>
    /// The value the tray shows. Ultra accounts have no session window, so Claude falls back to
    /// the weekly one. Zero is a real reading.
    /// </summary>
    public double? PrimaryUtilization(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude =>
            Claude.Usage?.Usage.FiveHour?.Utilization ?? Claude.Usage?.Usage.SevenDay?.Utilization,
        UsageProvider.Codex =>
            Codex.IsLoaded ? Codex.Usage?.RateLimit?.PrimaryWindow?.UsedPercent ?? 0 : null,
        UsageProvider.Gemini => Gemini.Usage?.PrimaryUtilization,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    public string MenuValue(UsageProvider provider)
    {
        if (PrimaryUtilization(provider) is { } utilization)
        {
            return RoundedPercent(utilization) + "%";
        }

        return StatusOf(provider) switch
        {
            ProviderStatus.Loading or ProviderStatus.Reconnecting => LoadingValue,
            ProviderStatus.Error or ProviderStatus.Stale => FailedValue,
            _ => UnknownValue,
        };
    }

    public bool HasAnyLoadedProvider =>
        _settings.VisibleProviders.Any(provider => StatusOf(provider) == ProviderStatus.Loaded);

    public double HighestPrimaryUtilization => _settings.VisibleProviders
        .Select(PrimaryUtilization)
        .Max() ?? 0;

    /// <summary>Shown only when loaded; Gemini keeps it while an older reading is shown.</summary>
    public string? PlanDisplayName(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => Claude.Usage?.Organization.PlanDisplayName,
        UsageProvider.Codex => Codex.Usage?.PlanDisplayName,
        UsageProvider.Gemini => Gemini.Usage?.PlanDisplayName,
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    public string? PlanCompactName(UsageProvider provider) => provider switch
    {
        UsageProvider.Claude => Claude.Usage?.Organization.Plan.CompactName(),
        UsageProvider.Codex => Codex.Usage?.PlanCompactName,
        UsageProvider.Gemini => Gemini.Usage?.PlanDisplayName.ToUpperInvariant(),
        _ => throw new ArgumentOutOfRangeException(nameof(provider), provider, null),
    };

    public string GeminiStatusText => L10n.T(
        Gemini.Status switch
        {
            ProviderStatus.Loaded => "logged_in",
            ProviderStatus.Loading => "loading",
            ProviderStatus.Reconnecting => "gemini_reconnecting",
            ProviderStatus.Stale => "gemini_stale",
            ProviderStatus.Error => "load_failed",
            _ => "gemini_connect",
        },
        _settings.Language);

    public string? GeminiUpdatedText => GeminiUpdatedAt is { } updatedAt
        ? L10n.Format(
            "gemini_last_updated",
            _settings.Language,
            updatedAt.ToLocalTime().ToString(
                _settings.Language == AppLanguage.Korean ? "M월 d일 tt h:mm" : "MMM d, h:mm tt",
                L10n.Culture(_settings.Language)))
        : null;

    public string GeminiStatusHelp => GeminiUpdatedText is { } updated
        ? $"Gemini · {GeminiStatusText}\n{updated}"
        : $"Gemini · {GeminiStatusText}";

    public TodayTokenSummary TodayTokens()
    {
        var today = Today;
        var activity = Codex.Usage?.TokenActivity;
        return new TodayTokenSummary(
            ClaudeTokenState(),
            CodexTokenState(activity?.TokensOn(today)),
            _settings.CodexVisible ? activity?.LatestBucketBefore(today) : null);
    }

    /// <summary>
    /// The reading used by history, companion moods and widget summaries. Hidden providers and
    /// providers that are not currently loaded are left out rather than recorded as zero.
    /// </summary>
    public UsageHistorySnapshot HistorySnapshot()
    {
        var claude = _settings.ClaudeVisible && Claude.IsLoaded ? Claude.Usage?.Usage : null;
        var codex = _settings.CodexVisible && Codex.IsLoaded ? Codex.Usage : null;
        var gemini = _settings.GeminiVisible && Gemini.IsLoaded ? Gemini.Usage : null;
        var claudeModels = ClaudeModelCounters(claude);
        var codexModels = CodexModelCounters(codex);
        return new UsageHistorySnapshot(
            claudeFiveHour: claude?.FiveHour?.Utilization,
            claudeWeekly: claude?.SevenDay?.Utilization,
            claudeModelMaximum: Highest(claudeModels),
            openAIFiveHour: StandardCodexWindow(codex, isWeekly: false),
            openAIWeekly: StandardCodexWindow(codex, isWeekly: true),
            openAIModelMaximum: Highest(codexModels),
            claudeTodayTokens: _settings.ClaudeVisible ? ClaudeTokensToday : null,
            openAITodayTokens: codex?.TokenActivity?.TokensOn(Today),
            claudeModelCounters: claudeModels,
            openAIModelCounters: codexModels,
            geminiFiveHour: gemini?.FiveHour?.Utilization,
            geminiWeekly: gemini?.Weekly?.Utilization);
    }

    /// <summary>Half away from zero and not clamped, like the macOS label.</summary>
    public static string RoundedPercent(double utilization) =>
        Math.Round(utilization, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);

    /// <summary>Tells every surface to redraw, for example after local midnight.</summary>
    public void NotifyChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public void Dispose() => _settings.PropertyChanged -= OnSettingsChanged;

    private static double? Highest(IReadOnlyCollection<UsageHistoryCounter> counters) =>
        counters.Count == 0 ? null : counters.Max(counter => counter.Utilization);

    // Chosen by window length, not by position: some plans send only a weekly window, first.
    private static double? StandardCodexWindow(OpenAIUsageData? usage, bool isWeekly) =>
        usage?.Counters
            .FirstOrDefault(counter => counter.Scope == OpenAIUsageCounterScope.Standard
                && counter.Kind.IsWeekly() == isWeekly)?
            .Window.UsedPercent;

    // History labels stay English on macOS because they are stored with the sample.
    private static UsageHistoryCounter[] ClaudeModelCounters(ClaudeUsageData? usage) =>
        [.. UsageDisplayMetrics.ForClaude(usage, AppLanguage.English)
            .Where(metric => metric.Id is not (UsageDisplayMetrics.FiveHourId or UsageDisplayMetrics.SevenDayId))
            .OrderBy(metric => metric.Id, StringComparer.Ordinal)
            .Select(metric => new UsageHistoryCounter(metric.Id, metric.Title, metric.Utilization))];

    private UsageHistoryCounter[] CodexModelCounters(OpenAIUsageData? usage) =>
        [.. (usage?.Counters ?? [])
            .Where(counter => counter.Scope != OpenAIUsageCounterScope.Standard)
            .Where(counter => _settings.ShowCodexSpark || !UsageDisplayMetrics.IsSpark(counter))
            .Select(counter => new UsageHistoryCounter(
                counter.Id,
                $"{counter.Name ?? "Codex model"} · {(counter.Kind.IsWeekly() ? "weekly" : "5-hour")}",
                counter.Window.UsedPercent))];

    private TodayTokenState ClaudeTokenState()
    {
        if (!_settings.ClaudeVisible)
        {
            return TodayTokenState.Hidden;
        }

        if (!_settings.UsageHistoryEnabled)
        {
            return TodayTokenState.Disabled;
        }

        return ClaudeTokensToday is { } tokens
            ? TodayTokenState.Available(tokens)
            : TodayTokenState.Pending;
    }

    private TodayTokenState CodexTokenState(long? tokens)
    {
        if (!_settings.CodexVisible)
        {
            return TodayTokenState.Hidden;
        }

        if (tokens is { } count)
        {
            return TodayTokenState.Available(count);
        }

        return Codex.Status is ProviderStatus.Loading or ProviderStatus.Loaded
            ? TodayTokenState.Pending
            : TodayTokenState.Unavailable;
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is { } name && RelevantSettings.Contains(name))
        {
            NotifyChanged();
        }
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        NotifyChanged();
    }
}

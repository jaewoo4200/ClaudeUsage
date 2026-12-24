using System.ComponentModel;
using System.Runtime.CompilerServices;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;
using WpfApplication = System.Windows.Application;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// State of the usage history window. It shows everything that was stored, including samples of a
/// service that is hidden now; only new samples leave hidden services out.
/// </summary>
public sealed class UsageHistoryDashboardViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly UsageHistoryStore _history;
    private readonly UsageStore _usage;
    private readonly AppSettings _settings;
    private UsageHistoryRange _range = UsageHistoryRange.Day;
    private UsageHistoryProviderScope _scope = UsageHistoryProviderScope.All;
    private UsageHistorySummary _summary = new(null, null, 0, 0);
    private bool _hasSamples;
    private bool _disposed;

    public UsageHistoryDashboardViewModel(
        UsageHistoryStore history,
        UsageStore usage,
        AppSettings settings)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _usage = usage ?? throw new ArgumentNullException(nameof(usage));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _history.Changed += OnHistoryChanged;
        _settings.PropertyChanged += OnSettingsChanged;
        ThemeResourceManager.ResourcesChanged += OnResourcesChanged;
        RebuildOptions();
        Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<UsageHistoryOption<UsageHistoryRange>> RangeOptions { get; private set; } = [];

    public IReadOnlyList<UsageHistoryOption<UsageHistoryProviderScope>> ScopeOptions { get; private set; } = [];

    public IReadOnlyList<UsageHistoryChartSeries> Series { get; private set; } = [];

    public UsageHistoryRange Range
    {
        get => _range;
        set
        {
            if (SetField(ref _range, value))
            {
                Refresh();
            }
        }
    }

    /// <summary>
    /// What the user picked. It is kept while only one service is shown and applies again as soon
    /// as a second one is.
    /// </summary>
    public UsageHistoryProviderScope Scope
    {
        get => _scope;
        set
        {
            if (SetField(ref _scope, value))
            {
                NotifyActiveScopeChanged();
                Refresh();
            }
        }
    }

    /// <summary>The scope in effect: the only visible service, or the user's choice.</summary>
    public UsageHistoryProviderScope ActiveScope => _settings.OnlyVisibleProvider switch
    {
        UsageProvider.Claude => UsageHistoryProviderScope.Claude,
        UsageProvider.Codex => UsageHistoryProviderScope.Codex,
        UsageProvider.Gemini => UsageHistoryProviderScope.Gemini,
        _ => Scope,
    };

    public bool IsScopePickerVisible => _settings.OnlyVisibleProvider is null;

    /// <summary>Whether today's cost card lists Claude Code. The card itself is always shown.</summary>
    public bool CostIncludesClaude => ActiveScope.Includes(UsageProvider.Claude);

    /// <summary>Whether today's cost card lists Codex. The card itself is always shown.</summary>
    public bool CostIncludesCodex => ActiveScope.Includes(UsageProvider.Codex);

    public string PeakText => _summary.PeakText;

    public string ChangeText => _summary.ChangeText;

    public string SampleCountText => _summary.SampleCountText;

    public string ResetCountText => _summary.ResetCountText;

    /// <summary>A missing change counts as non-negative, which gives it the warning colour.</summary>
    public bool IsChangeNonNegative => _summary.Change is null or >= 0;

    public bool HasDetectedResets => _summary.ResetCount > 0;

    /// <summary>False when the active scope has nothing to draw, even if samples exist.</summary>
    public bool HasChartData => Series.Count > 0;

    /// <summary>True while there is anything to clear, in any range.</summary>
    public bool HasSamples
    {
        get => _hasSamples;
        private set => SetField(ref _hasSamples, value);
    }

    public bool IsTrackingDisabled => !_settings.UsageHistoryEnabled;

    /// <summary>Reads the history again, for example when the window comes back to the front.</summary>
    public void Refresh()
    {
        var cutoff = _usage.Now - Range.Interval();
        var samples = _history.Samples
            .Where(sample => sample.Timestamp >= cutoff)
            .OrderBy(sample => sample.Timestamp)
            .ToArray();

        _summary = UsageHistorySummary.For(samples, ActiveScope);
        Series = UsageHistorySeriesBuilder.Build(
            samples,
            ActiveScope,
            _settings.Language,
            IsDarkSurface());
        HasSamples = _history.HasSamples;
        OnPropertyChanged(nameof(PeakText));
        OnPropertyChanged(nameof(ChangeText));
        OnPropertyChanged(nameof(IsChangeNonNegative));
        OnPropertyChanged(nameof(SampleCountText));
        OnPropertyChanged(nameof(ResetCountText));
        OnPropertyChanged(nameof(HasDetectedResets));
        OnPropertyChanged(nameof(Series));
        OnPropertyChanged(nameof(HasChartData));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _history.Changed -= OnHistoryChanged;
        _settings.PropertyChanged -= OnSettingsChanged;
        ThemeResourceManager.ResourcesChanged -= OnResourcesChanged;
    }

    private void RebuildOptions()
    {
        RangeOptions =
        [
            new(UsageHistoryRange.Hour, T("history_range_hour")),
            new(UsageHistoryRange.Day, T("history_range_day")),
            new(UsageHistoryRange.Week, T("history_range_week")),
            new(UsageHistoryRange.TwoWeeks, T("history_range_two_weeks")),
        ];
        ScopeOptions =
        [
            new(UsageHistoryProviderScope.All, T("history_scope_all")),
            new(UsageHistoryProviderScope.Claude, T("history_scope_claude")),
            new(UsageHistoryProviderScope.Codex, T("history_scope_codex")),
            new(UsageHistoryProviderScope.Gemini, "Gemini"),
        ];
        OnPropertyChanged(nameof(RangeOptions));
        OnPropertyChanged(nameof(ScopeOptions));

        // A list that receives new items has lost its selection, so it has to read it again.
        OnPropertyChanged(nameof(Range));
        OnPropertyChanged(nameof(Scope));
    }

    private string T(string key) => L10n.T(key, _settings.Language);

    private void NotifyActiveScopeChanged()
    {
        OnPropertyChanged(nameof(ActiveScope));
        OnPropertyChanged(nameof(IsScopePickerVisible));
        OnPropertyChanged(nameof(CostIncludesClaude));
        OnPropertyChanged(nameof(CostIncludesCodex));
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => Dispatch(Refresh);

    /// <summary>The line colours differ between light and dark windows.</summary>
    private void OnResourcesChanged(object? sender, EventArgs e) => Dispatch(Refresh);

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.UsageHistoryEnabled):
                Dispatch(() => OnPropertyChanged(nameof(IsTrackingDisabled)));
                break;
            case nameof(AppSettings.VisibleProviders):
                Dispatch(() =>
                {
                    NotifyActiveScopeChanged();
                    Refresh();
                });
                break;
            case nameof(AppSettings.Language):
                Dispatch(() =>
                {
                    RebuildOptions();
                    Refresh();
                });
                break;
        }
    }

    /// <summary>The history store reports changes on the thread that saved them.</summary>
    private void Dispatch(Action action)
    {
        void RunIfActive()
        {
            if (!_disposed)
            {
                action();
            }
        }

        var dispatcher = WpfApplication.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            RunIfActive();
        }
        else
        {
            _ = dispatcher.BeginInvoke(RunIfActive);
        }
    }

    /// <summary>The applied window colour decides, which also covers the system and contrast themes.</summary>
    private bool IsDarkSurface()
    {
        if (WpfApplication.Current is not { } application
            || !application.Dispatcher.CheckAccess()
            || application.TryFindResource("WindowBackgroundBrush") is not SolidColorBrush background)
        {
            return _settings.Appearance == AppearanceMode.Dark;
        }

        var color = background.Color;
        return (0.2126 * color.ScR) + (0.7152 * color.ScG) + (0.0722 * color.ScB) < 0.2;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

using System.Collections.ObjectModel;
using System.ComponentModel;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// The rows of one provider. A refresh changes the existing row objects and adds or removes only
/// rows whose limit appeared or disappeared.
/// </summary>
public sealed class UsageMetricListViewModel : IDisposable
{
    private readonly UsageStore _store;
    private readonly ObservableCollection<UsageMetricRowViewModel> _rows = [];

    public UsageMetricListViewModel(UsageStore store, UsageProvider provider)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        Provider = provider;
        Rows = new ReadOnlyObservableCollection<UsageMetricRowViewModel>(_rows);
        _store.Changed += OnStoreChanged;
        _store.Settings.PropertyChanged += OnSettingChanged;
        Refresh();
    }

    /// <summary>Raised after the readings of the rows changed.</summary>
    public event EventHandler? Refreshed;

    public UsageProvider Provider { get; }

    public ReadOnlyObservableCollection<UsageMetricRowViewModel> Rows { get; }

    public void Refresh()
    {
        var metrics = _store.MetricsFor(Provider);
        var breakdown = Provider == UsageProvider.Claude ? _store.ClaudeWeeklyBreakdown : null;
        for (var index = 0; index < metrics.Count; index++)
        {
            var metric = metrics[index];
            Place(index, metric, metric.Id == UsageDisplayMetrics.SevenDayId ? breakdown : null);
        }

        while (_rows.Count > metrics.Count)
        {
            _rows.RemoveAt(_rows.Count - 1);
        }

        Refreshed?.Invoke(this, EventArgs.Empty);
    }

    /// <returns>When the first text changes next.</returns>
    internal DateTimeOffset? UpdateTimers(DateTimeOffset now, bool shortWeekly) =>
        _rows.Select(row => row.UpdateTimer(now, shortWeekly)).ToArray().Min();

    public void Dispose()
    {
        _store.Changed -= OnStoreChanged;
        _store.Settings.PropertyChanged -= OnSettingChanged;
    }

    private void Place(int index, UsageDisplayMetric metric, ClaudeUsageBreakdown? breakdown)
    {
        for (var candidate = index; candidate < _rows.Count; candidate++)
        {
            if (_rows[candidate].Id != metric.Id)
            {
                continue;
            }

            if (candidate != index)
            {
                _rows.Move(candidate, index);
            }

            _rows[index].Apply(metric, breakdown);
            return;
        }

        _rows.Insert(index, new UsageMetricRowViewModel(metric, breakdown));
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Refresh();

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        // macOS rebuilds the dropdown for these two, which closes a pinned mix.
        if (e.PropertyName is nameof(AppSettings.Theme) or nameof(AppSettings.Language))
        {
            foreach (var row in _rows)
            {
                row.IsPinned = false;
            }
        }
    }
}

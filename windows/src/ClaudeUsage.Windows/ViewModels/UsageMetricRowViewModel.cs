using System.ComponentModel;
using System.Runtime.CompilerServices;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Design;

namespace ClaudeUsage.Windows.ViewModels;

/// <summary>
/// One usage row. The object lives as long as its limit is listed, so hovering, the pinned mix and
/// keyboard focus survive refreshes and countdown ticks.
/// </summary>
public sealed class UsageMetricRowViewModel : INotifyPropertyChanged
{
    private UsageDisplayMetric _metric;
    private ClaudeUsageBreakdown? _breakdown;
    private string _timerText = GaugeCountdown.UnavailableText;
    private bool _isHovering;
    private bool _isPinned;

    public UsageMetricRowViewModel(UsageDisplayMetric metric, ClaudeUsageBreakdown? breakdown = null)
    {
        _metric = metric ?? throw new ArgumentNullException(nameof(metric));
        _breakdown = breakdown;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id => _metric.Id;

    public string Title => _metric.Title;

    public double Utilization => _metric.Utilization;

    public DateTimeOffset? ResetsAt => _metric.ResetsAt;

    public bool IsWeekly => _metric.IsWeekly;

    public UsageLevel Level => UsageLevels.Of(_metric.Utilization);

    /// <summary>Whole percent without the sign, not clamped to 100.</summary>
    public string PercentText => UsageStore.RoundedPercent(_metric.Utilization);

    /// <summary>The Claude weekly mix. Only the 7-day row carries it.</summary>
    public ClaudeUsageBreakdown? Breakdown => _breakdown;

    public string TimerText
    {
        get => _timerText;
        private set => Set(ref _timerText, value);
    }

    public bool IsHovering
    {
        get => _isHovering;
        set
        {
            if (Set(ref _isHovering, value))
            {
                Raise(nameof(IsOpen));
            }
        }
    }

    public bool IsPinned
    {
        get => _isPinned;
        set
        {
            if (Set(ref _isPinned, value))
            {
                Raise(nameof(IsOpen));
            }
        }
    }

    /// <summary>Whether the flyout shows the mix under this row.</summary>
    public bool IsOpen => _breakdown is not null && (_isHovering || _isPinned);

    internal void Apply(UsageDisplayMetric metric, ClaudeUsageBreakdown? breakdown)
    {
        ArgumentNullException.ThrowIfNull(metric);
        var isSame = _metric == metric && ReferenceEquals(_breakdown, breakdown);
        if (isSame)
        {
            return;
        }

        _metric = metric;
        _breakdown = breakdown;
        Raise(string.Empty);
    }

    /// <returns>When the text changes next.</returns>
    internal DateTimeOffset? UpdateTimer(DateTimeOffset now, bool shortWeekly)
    {
        TimerText = GaugeCountdown.Text(ResetsAt, now, IsWeekly, shortWeekly);
        return UsageCountdownSchedule.Next(now, ResetsAt, IsWeekly, shortWeekly);
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        Raise(propertyName);
        return true;
    }

    private void Raise(string? propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

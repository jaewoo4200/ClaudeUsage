using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Shows one page and lets the next one take its place: both fade while one leaves to the right and
/// the other comes in from there. Only the new page counts for the height of the widget.
/// </summary>
internal sealed class WidgetPageHost : Grid, IDisposable
{
    internal static readonly TimeSpan TransitionDuration = TimeSpan.FromMilliseconds(180);

    /// <summary>The "ease in and out" curve of macOS.</summary>
    private static readonly KeySpline Easing = CreateEasing();

    private readonly AppSettings _settings;
    private readonly SystemMotionSettings _motion;
    private readonly Canvas _leaving = new() { IsHitTestVisible = false };
    private ProviderWidgetSection? _current;
    private ProviderWidgetSection? _previous;

    public WidgetPageHost(AppSettings settings, SystemMotionSettings? motion = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _motion = motion ?? SystemMotionSettings.Current;
        AutomationProperties.SetAutomationId(this, "widget-pages");
        Children.Add(_leaving);
        PropertyChangedEventManager.AddHandler(
            _motion, OnMotionChanged, nameof(SystemMotionSettings.AnimationsEnabled));
    }

    /// <summary>The shown page, and the one before it while it leaves.</summary>
    public IEnumerable<ProviderWidgetSection> Sections =>
        new[] { _current, _previous }.OfType<ProviderWidgetSection>();

    internal bool IsMoving => _previous is not null;

    private bool CanMove => _motion.AnimationsEnabled && !_settings.ReducedMotion && IsVisible;

    /// <summary>Takes over <paramref name="page"/> and disposes it when another one replaced it.</summary>
    public void Show(ProviderWidgetSection page, bool animate)
    {
        Finish();
        var replaced = _current;
        _current = page;
        if (replaced is null)
        {
            Children.Add(page);
            return;
        }

        Children.Remove(replaced);
        Children.Add(page);
        if (!animate || !CanMove)
        {
            replaced.Dispose();
            return;
        }

        _previous = replaced;
        replaced.Width = ActualWidth;
        _leaving.Children.Add(replaced);
        Slide(replaced, from: 0, to: ActualWidth);
        Fade(replaced, from: 1, to: 0);
        Slide(page, from: ActualWidth, to: 0);
        Fade(page, from: 0, to: 1, completed: () =>
        {
            if (ReferenceEquals(_current, page))
            {
                Finish();
            }
        });
    }

    public void Dispose() => PropertyChangedEventManager.RemoveHandler(
        _motion, OnMotionChanged, nameof(SystemMotionSettings.AnimationsEnabled));

    /// <summary>Puts the new page in its place at once and drops the old one.</summary>
    private void Finish()
    {
        if (_current is { } page)
        {
            page.BeginAnimation(OpacityProperty, null);
            page.Opacity = 1;
            page.RenderTransform = Transform.Identity;
        }

        if (_previous is not { } previous)
        {
            return;
        }

        _previous = null;
        _leaving.Children.Clear();
        previous.Dispose();
    }

    private void OnMotionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_motion.AnimationsEnabled)
        {
            Finish();
        }
    }

    private static void Slide(ProviderWidgetSection page, double from, double to)
    {
        var position = new TranslateTransform(from, 0);
        page.RenderTransform = position;
        position.BeginAnimation(TranslateTransform.XProperty, Create(from, to));
    }

    private static void Fade(ProviderWidgetSection page, double from, double to, Action? completed = null)
    {
        var fading = Create(from, to);
        if (completed is not null)
        {
            fading.Completed += (_, _) => completed();
        }

        page.Opacity = from;
        page.BeginAnimation(OpacityProperty, fading);
    }

    private static DoubleAnimationUsingKeyFrames Create(double from, double to) => new()
    {
        Duration = TransitionDuration,
        KeyFrames =
        {
            new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)),
            new SplineDoubleKeyFrame(to, KeyTime.FromTimeSpan(TransitionDuration), Easing),
        },
    };

    private static KeySpline CreateEasing()
    {
        var easing = new KeySpline(0.42, 0, 0.58, 1);
        easing.Freeze();
        return easing;
    }
}

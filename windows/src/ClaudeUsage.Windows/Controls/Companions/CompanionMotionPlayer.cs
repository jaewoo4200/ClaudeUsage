using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// Moves the parts of a drawing. Mimo runs on endless loops that need no code per frame. The other
/// characters ease to a new pose at intervals. At rest every part is in its pose at time zero.
/// </summary>
internal sealed class CompanionMotionPlayer
{
    private const double SmallestStep = 0.0001;
    private static readonly KeySpline EaseInOut = new(0.42, 0, 0.58, 1);

    private readonly TimeProvider _time;
    private readonly DispatcherTimer _timer = new();
    private CompanionArtwork? _artwork;
    private MimoAnimationMode _mode;

    public CompanionMotionPlayer(TimeProvider time)
    {
        _time = time;
        _timer.Tick += (_, _) => ShowNextPose();
    }

    public bool IsPlaying => _artwork is not null;

    /// <summary>Puts every part of a new drawing in its still pose.</summary>
    public static void Rest(CompanionArtwork artwork) => Show(artwork, seconds: 0);

    /// <summary>Does nothing when this drawing already moves in this mode.</summary>
    public void Play(CompanionArtwork artwork, MimoAnimationMode mode)
    {
        if (ReferenceEquals(_artwork, artwork) && _mode == mode)
        {
            return;
        }

        Stop();
        if (mode.UpdateInterval(artwork.Key.Mood) is not { } interval)
        {
            return;
        }

        _artwork = artwork;
        _mode = mode;
        if (artwork.Key.Kind == CompanionKind.Mimo)
        {
            StartLoops(artwork, mode);
            return;
        }

        var now = _time.GetUtcNow();
        Show(artwork, CompanionClock.PoseTime(now, interval));
        ScheduleNextPose(now, interval);
    }

    public void Stop()
    {
        _timer.Stop();
        if (_artwork is not { } artwork)
        {
            return;
        }

        foreach (var channel in artwork.Channels)
        {
            channel.Target.BeginAnimation(channel.Property, null);
        }

        Rest(artwork);
        _artwork = null;
    }

    /// <summary>Eases to the pose of the current moment. The timer calls this.</summary>
    internal void ShowNextPose()
    {
        _timer.Stop();
        if (_artwork is not { } artwork || _mode.UpdateInterval(artwork.Key.Mood) is not { } interval)
        {
            return;
        }

        var now = _time.GetUtcNow();
        var pose = Resolve(artwork, CompanionClock.PoseTime(now, interval));
        var duration = _mode.TransitionDuration(artwork.Key.Mood);
        foreach (var channel in artwork.Channels)
        {
            Ease(channel, channel.Value(pose), duration);
        }

        ScheduleNextPose(now, interval);
    }

    private void ScheduleNextPose(DateTimeOffset now, TimeSpan interval)
    {
        _timer.Interval = CompanionClock.UntilNextPose(now, interval);
        _timer.Start();
    }

    /// <summary>Puts every part where it is at one moment.</summary>
    internal static void Show(CompanionArtwork artwork, double seconds)
    {
        var pose = Resolve(artwork, seconds);
        foreach (var channel in artwork.Channels)
        {
            ((DependencyObject)channel.Target).SetValue(channel.Property, channel.Value(pose));
        }
    }

    // The property itself already holds the new value, so nothing keeps running after the move.
    private static void Ease(MotionChannel channel, double value, TimeSpan duration)
    {
        var target = (DependencyObject)channel.Target;
        var current = (double)target.GetValue(channel.Property);
        target.SetValue(channel.Property, value);
        if (Math.Abs(current - value) < SmallestStep)
        {
            channel.Target.BeginAnimation(channel.Property, null);
            return;
        }

        var animation = new DoubleAnimationUsingKeyFrames
        {
            Duration = duration,
            FillBehavior = FillBehavior.Stop,
            KeyFrames =
            [
                new DiscreteDoubleKeyFrame(current, KeyTime.FromPercent(0)),
                new SplineDoubleKeyFrame(value, KeyTime.FromPercent(1), EaseInOut),
            ],
        };
        animation.Freeze();
        channel.Target.BeginAnimation(channel.Property, animation);
    }

    private static void StartLoops(CompanionArtwork artwork, MimoAnimationMode mode)
    {
        foreach (var channel in artwork.Channels)
        {
            if (MimoLoops.Create(channel.Loop, artwork.Key.Mood, channel.Value) is { } loop)
            {
                channel.Target.BeginAnimation(channel.Property, Animate(loop, mode));
            }
        }
    }

    internal static DoubleAnimationUsingKeyFrames Animate(MimoLoop loop, MimoAnimationMode mode)
    {
        var animation = new DoubleAnimationUsingKeyFrames
        {
            Duration = loop.Period,
            RepeatBehavior = RepeatBehavior.Forever,
        };
        foreach (var keyframe in loop.Keyframes)
        {
            animation.KeyFrames.Add(
                new LinearDoubleKeyFrame(keyframe.Value, KeyTime.FromPercent(keyframe.Fraction)));
        }

        Timeline.SetDesiredFrameRate(animation, MimoLoops.FramesPerSecond(mode));
        animation.Freeze();
        return animation;
    }

    private static CompanionPose Resolve(CompanionArtwork artwork, double seconds) =>
        CompanionPoseResolver.Resolve(artwork.Key.Kind, artwork.Key.Mood, seconds);
}

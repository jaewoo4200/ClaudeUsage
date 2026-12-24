using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>
/// The arrow of the refresh button. It turns while usage is being read, but only as long as
/// somebody can see it and Windows animations are on.
/// </summary>
internal sealed class RefreshMark : Decorator
{
    private static readonly TimeSpan TurnDuration = TimeSpan.FromMilliseconds(800);

    private readonly RotateTransform _rotation = new();
    private readonly SystemMotionSettings _motion;
    private readonly SurfaceActivity _surface;
    private bool _isRefreshing;

    public RefreshMark()
        : this(SystemMotionSettings.Current)
    {
    }

    internal RefreshMark(SystemMotionSettings motion, ScreenState? screen = null)
    {
        _motion = motion ?? throw new ArgumentNullException(nameof(motion));
        Child = new FlyoutGlyph { Kind = FlyoutGlyphKind.Refresh };
        RenderTransform = _rotation;
        RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        _surface = new SurfaceActivity(this, _ => Update(), screen);

        // The settings live as long as the app, so they must not keep the mark alive.
        PropertyChangedEventManager.AddHandler(
            _motion,
            (_, _) => Update(),
            nameof(SystemMotionSettings.AnimationsEnabled));
    }

    public bool IsRefreshing
    {
        get => _isRefreshing;
        set
        {
            _isRefreshing = value;
            Update();
        }
    }

    internal bool IsTurning { get; private set; }

    private void Update()
    {
        var shouldTurn = IsRefreshing && _surface.IsActive && _motion.AnimationsEnabled;
        if (shouldTurn == IsTurning)
        {
            return;
        }

        IsTurning = shouldTurn;
        _rotation.BeginAnimation(RotateTransform.AngleProperty, shouldTurn
            ? new DoubleAnimation(0, 360, TurnDuration) { RepeatBehavior = RepeatBehavior.Forever }
            : null);
    }
}

using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Companions;
using ClaudeUsage.Windows.Services;
using Brush = System.Windows.Media.Brush;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Controls;

public enum CompanionPresentationMode
{
    /// <summary>Beside or above the provider cards of a narrow widget.</summary>
    Compact,

    /// <summary>In the dropdown.</summary>
    Summary,

    /// <summary>In the horizontal widget.</summary>
    Wide,
}

/// <summary>
/// A companion with its name, mood, message and recent activity. Hosts that have a view model can
/// use <see cref="CompanionPanel"/>, which fills in every property here.
/// </summary>
public partial class CompanionControl : UserControl
{
    private const double BadgeOpacity = 0.12;

    public static readonly DependencyProperty CompanionProperty =
        Register(nameof(Companion), CompanionKind.Mimo, OnCompanionChanged);

    public static readonly DependencyProperty MoodProperty =
        Register(nameof(Mood), PetMood.Waiting, OnMoodChanged);

    public static readonly DependencyProperty AnimationModeProperty =
        Register(nameof(AnimationMode), MimoAnimationMode.Automatic);

    public static readonly DependencyProperty ReducedMotionProperty = Register(nameof(ReducedMotion), false);

    public static readonly DependencyProperty IsMotionAllowedProperty = Register(nameof(IsMotionAllowed), true);

    public static readonly DependencyProperty BubbleTextProperty = Register(nameof(BubbleText), string.Empty);

    public static readonly DependencyProperty MoodTitleProperty = Register(nameof(MoodTitle), string.Empty);

    public static readonly DependencyProperty DetailTextProperty = Register(nameof(DetailText), string.Empty);

    public static readonly DependencyProperty PressureProperty = Register(nameof(Pressure), 0d);

    public static readonly DependencyProperty AvatarSizeProperty =
        Register(nameof(AvatarSize), 66d, OnAvatarSizeChanged, CoerceAvatarSize);

    public static readonly DependencyProperty TrendPointsProperty =
        Register<IEnumerable<double>?>(nameof(TrendPoints), null);

    public static readonly DependencyProperty ShowDetailsProperty =
        Register(nameof(ShowDetails), true, OnShowDetailsChanged);

    public static readonly DependencyProperty PresentationModeProperty =
        Register(nameof(PresentationMode), CompanionPresentationMode.Compact, OnPresentationModeChanged);

    internal static readonly DependencyProperty StateBrushProperty =
        Register<Brush?>(nameof(StateBrush), null, OnStateBrushChanged);

    public CompanionControl()
        : this(SystemMotionSettings.Current)
    {
    }

    internal CompanionControl(
        SystemMotionSettings systemMotionSettings,
        ScreenState? screen = null,
        TimeProvider? time = null)
    {
        Avatar = new CompanionAvatar(systemMotionSettings, screen, time)
        {
            HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
        };
        InitializeComponent();
        BindAvatar();
        LayoutGrid.Children.Insert(0, Avatar);
        SetResourceReference(StateBrushProperty, CompanionPalette.StateKey(Mood));
        MinHeight = AvatarSize;
        NameText.Text = Companion.DisplayName();
        MoodBadge.SizeChanged += (_, e) => MoodBadge.CornerRadius = new CornerRadius(e.NewSize.Height / 2);
        ApplyLayout();
    }

    public CompanionKind Companion
    {
        get => (CompanionKind)GetValue(CompanionProperty);
        set => SetValue(CompanionProperty, value);
    }

    public PetMood Mood
    {
        get => (PetMood)GetValue(MoodProperty);
        set => SetValue(MoodProperty, value);
    }

    public MimoAnimationMode AnimationMode
    {
        get => (MimoAnimationMode)GetValue(AnimationModeProperty);
        set => SetValue(AnimationModeProperty, value);
    }

    public bool ReducedMotion
    {
        get => (bool)GetValue(ReducedMotionProperty);
        set => SetValue(ReducedMotionProperty, value);
    }

    /// <summary>False stops the companion for a reason only the host knows.</summary>
    public bool IsMotionAllowed
    {
        get => (bool)GetValue(IsMotionAllowedProperty);
        set => SetValue(IsMotionAllowedProperty, value);
    }

    public string BubbleText
    {
        get => (string)GetValue(BubbleTextProperty);
        set => SetValue(BubbleTextProperty, value);
    }

    public string MoodTitle
    {
        get => (string)GetValue(MoodTitleProperty);
        set => SetValue(MoodTitleProperty, value);
    }

    public string DetailText
    {
        get => (string)GetValue(DetailTextProperty);
        set => SetValue(DetailTextProperty, value);
    }

    public double Pressure
    {
        get => (double)GetValue(PressureProperty);
        set => SetValue(PressureProperty, value);
    }

    public double AvatarSize
    {
        get => (double)GetValue(AvatarSizeProperty);
        set => SetValue(AvatarSizeProperty, value);
    }

    public IEnumerable<double>? TrendPoints
    {
        get => (IEnumerable<double>?)GetValue(TrendPointsProperty);
        set => SetValue(TrendPointsProperty, value);
    }

    public bool ShowDetails
    {
        get => (bool)GetValue(ShowDetailsProperty);
        set => SetValue(ShowDetailsProperty, value);
    }

    public CompanionPresentationMode PresentationMode
    {
        get => (CompanionPresentationMode)GetValue(PresentationModeProperty);
        set => SetValue(PresentationModeProperty, value);
    }

    internal static bool ForceMotionForDiagnostics
    {
        get => CompanionAvatar.ForceMotionForDiagnostics;
        set => CompanionAvatar.ForceMotionForDiagnostics = value;
    }

    internal CompanionAvatar Avatar { get; }

    internal bool EffectiveReducedMotionForDiagnostics => Avatar.EffectiveReducedMotion;

    /// <summary>The colour of the mood.</summary>
    internal Brush? StateBrush
    {
        get => (Brush?)GetValue(StateBrushProperty);
        set => SetValue(StateBrushProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() =>
        PresentationMode == CompanionPresentationMode.Summary
            ? base.OnCreateAutomationPeer()
            : new CombinedPeer(this);

    private void BindAvatar()
    {
        Bind(CompanionAvatar.CompanionProperty, nameof(Companion));
        Bind(CompanionAvatar.MoodProperty, nameof(Mood));
        Bind(CompanionAvatar.PressureProperty, nameof(Pressure));
        Bind(CompanionAvatar.AvatarSizeProperty, nameof(AvatarSize));
        Bind(CompanionAvatar.AnimationModeProperty, nameof(AnimationMode));
        Bind(CompanionAvatar.ReducedMotionProperty, nameof(ReducedMotion));
        Bind(CompanionAvatar.IsMotionAllowedProperty, nameof(IsMotionAllowed));

        void Bind(DependencyProperty property, string path) =>
            Avatar.SetBinding(property, new System.Windows.Data.Binding(path) { Source = this });
    }

    private void ApplyLayout()
    {
        var metrics = CompanionLayoutMetrics.For(PresentationMode);
        Avatar.VerticalAlignment = metrics.Alignment;
        Details.VerticalAlignment = metrics.Alignment;
        Details.Margin = new Thickness(metrics.AvatarGap, 0, 0, 0);

        NameRow.Height = metrics.NameRowHeight;
        NameText.FontSize = metrics.NameSize;
        MoodBadge.Margin = new Thickness(metrics.BadgeGap, 0, 0, 0);
        MoodBadge.Padding = metrics.BadgePadding;
        MoodText.FontSize = metrics.BadgeSize;

        MessageText.Margin = new Thickness(0, metrics.RowGap, 0, metrics.RowGap);
        MessageText.FontSize = metrics.MessageSize;
        MessageText.FontWeight = metrics.MessageWeight;
        MessageText.LineHeight = metrics.MessageLineHeight;
        MessageText.MaxHeight = metrics.MessageLineHeight * metrics.MessageLines;
        MessageText.MinHeight = metrics.MessageMinimumHeight;

        DetailRow.Height = metrics.DetailRowHeight;
        DetailMessage.FontSize = metrics.DetailSize;
        DetailMessage.FontWeight = metrics.DetailWeight;
        DetailScale.MinimumScale = metrics.DetailMinimumScale;
        Sparkline.Width = metrics.SparklineSize.Width;
        Sparkline.Height = metrics.SparklineSize.Height;
        Sparkline.Margin = new Thickness(metrics.SparklineGap, 0, 0, 0);
    }

    private static void OnCompanionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionControl)sender).NameText.Text = ((CompanionKind)e.NewValue).DisplayName();

    private static void OnMoodChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionControl)sender).SetResourceReference(
            StateBrushProperty,
            CompanionPalette.StateKey((PetMood)e.NewValue));

    private static void OnStateBrushChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionControl)sender).MoodBadge.Background = e.NewValue is SolidColorBrush solid
            ? CompanionPaint.Fill(CompanionPaint.WithOpacity(solid.Color, solid.Opacity * BadgeOpacity))
            : null;

    private static void OnAvatarSizeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionControl)sender).MinHeight = (double)e.NewValue;

    private static void OnShowDetailsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionControl)sender).Details.Visibility =
            (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed;

    private static void OnPresentationModeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionControl)sender).ApplyLayout();

    private static object CoerceAvatarSize(DependencyObject sender, object value) =>
        Math.Clamp((double)value, CompanionAvatar.SmallestSize, CompanionAvatar.LargestSize);

    private static DependencyProperty Register<T>(
        string name,
        T defaultValue,
        PropertyChangedCallback? changed = null,
        CoerceValueCallback? coerce = null) => DependencyProperty.Register(
            name,
            typeof(T),
            typeof(CompanionControl),
            new FrameworkPropertyMetadata(defaultValue, changed, coerce));

    /// <summary>A widget reads its companion as one sentence: name, mood and message.</summary>
    private sealed class CombinedPeer(CompanionControl owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetClassNameCore() => nameof(CompanionControl);

        protected override string GetNameCore()
        {
            var control = (CompanionControl)Owner;
            var given = AutomationProperties.GetName(control);
            return given.Length > 0
                ? given
                : string.Join(
                    ", ",
                    new[] { control.Companion.DisplayName(), control.MoodTitle, control.BubbleText }
                        .Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}

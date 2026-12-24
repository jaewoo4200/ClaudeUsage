using System.ComponentModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using Brush = System.Windows.Media.Brush;
using Size = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls.Companions;

/// <summary>
/// A companion inside its usage ring. The ring reaches slightly beyond the avatar, so hosts must not
/// clip. The companion moves only while it can be seen and nothing asks for stillness.
/// </summary>
public sealed class CompanionAvatar : Grid
{
    public const double SmallestSize = 30;
    public const double LargestSize = 120;

    public static readonly DependencyProperty CompanionProperty =
        Register(nameof(Companion), CompanionKind.Mimo, OnCharacterChanged);

    public static readonly DependencyProperty MoodProperty =
        Register(nameof(Mood), PetMood.Waiting, OnMoodChanged);

    public static readonly DependencyProperty PressureProperty =
        Register(nameof(Pressure), 0d, OnPressureChanged);

    public static readonly DependencyProperty AvatarSizeProperty =
        Register(nameof(AvatarSize), 66d, OnAvatarSizeChanged, CoerceAvatarSize);

    public static readonly DependencyProperty AnimationModeProperty =
        Register(nameof(AnimationMode), MimoAnimationMode.Automatic, OnMotionChanged);

    public static readonly DependencyProperty ReducedMotionProperty =
        Register(nameof(ReducedMotion), false, OnMotionChanged);

    public static readonly DependencyProperty IsMotionAllowedProperty =
        Register(nameof(IsMotionAllowed), true, OnMotionChanged);

    private static readonly DependencyProperty StateBrushProperty =
        Register<Brush?>("StateBrush", null, OnCharacterChanged);

    private static readonly DependencyProperty LevelBrushProperty =
        Register<Brush?>("LevelBrush", null, OnCharacterChanged);

    private static readonly DependencyProperty SecondaryBrushProperty =
        Register<Brush?>("SecondaryBrush", null, OnCharacterChanged);

    private static readonly DependencyProperty BodyBrushProperty =
        Register<Brush?>("BodyBrush", null, OnCharacterChanged);

    private static readonly DependencyProperty MoodTitleProperty =
        Register("MoodTitle", string.Empty, (_, _) => { });

    private readonly CompanionRing _ring = new();
    private readonly Viewbox _character = new() { IsHitTestVisible = false };
    private readonly SystemMotionSettings _motionSettings;
    private readonly SurfaceActivity _surface;
    private readonly CompanionMotionPlayer _player;
    private readonly TimeProvider _time;
    private CompanionArtwork? _artwork;
    private CodexPetSprite? _pet;

    public CompanionAvatar()
        : this(SystemMotionSettings.Current)
    {
    }

    internal CompanionAvatar(
        SystemMotionSettings motionSettings,
        ScreenState? screen = null,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(motionSettings);
        _motionSettings = motionSettings;
        _time = time ?? TimeProvider.System;
        _player = new CompanionMotionPlayer(_time);
        _surface = new SurfaceActivity(this, _ => UpdateMotion(), screen);

        // Rounding to whole pixels would shift the parts of the drawing against each other.
        UseLayoutRounding = false;
        SnapsToDevicePixels = false;
        Width = AvatarSize;
        Height = AvatarSize;
        Children.Add(_ring);
        Children.Add(_character);
        ReferToTheme();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    /// <summary>
    /// The pet store of the app. Set it once at startup, before the first window opens. Without it
    /// the Codex pet is a paw.
    /// </summary>
    public static ICodexPetSource? SharedCodexPetSource { get; set; }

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

    /// <summary>The highest usage in percent.</summary>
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

    /// <summary>What a screen reader says, for example "Mimo, Calm".</summary>
    public string AccessibleName
    {
        get
        {
            var title = (string)GetValue(MoodTitleProperty);
            return title.Length == 0 ? Companion.DisplayName() : $"{Companion.DisplayName()}, {title}";
        }
    }

    internal static bool ForceMotionForDiagnostics { get; set; }

    /// <summary>Replaces <see cref="SharedCodexPetSource"/> for this avatar.</summary>
    internal ICodexPetSource? CodexPetSource { get; init; }

    internal bool EffectiveReducedMotion =>
        ReducedMotion || (!ForceMotionForDiagnostics && _motionSettings.ReduceMotion);

    internal bool IsPlaying => _player.IsPlaying;

    /// <summary>How often the character was drawn. Hiding and showing it must not add to this.</summary>
    internal int ArtworkRevision { get; private set; }

    internal CompanionArtwork? Artwork => _artwork;

    internal CodexPetSprite? Pet => _pet;

    internal CompanionMotionPlayer Player => _player;

    protected override Size MeasureOverride(Size constraint)
    {
        EnsureArtwork();
        return base.MeasureOverride(constraint);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new AvatarPeer(this);

    private bool CanMove =>
        _surface.IsActive && IsMotionAllowed && !EffectiveReducedMotion && AnimationMode != MimoAnimationMode.Still;

    private void ReferToTheme()
    {
        _ring.SetResourceReference(CompanionRing.TrackProperty, CompanionPalette.RingTrackKey);
        SetResourceReference(SecondaryBrushProperty, CompanionPalette.AccentSecondaryKey);
        SetResourceReference(BodyBrushProperty, CompanionPalette.BodyKey);
        SetResourceReference(LevelBrushProperty, CompanionPalette.LevelKey(Pressure));
        ReferToMood();
    }

    private void ReferToMood()
    {
        var stateKey = CompanionPalette.StateKey(Mood);
        SetResourceReference(StateBrushProperty, stateKey);
        _ring.SetResourceReference(CompanionRing.ProgressProperty, stateKey);
        SetResourceReference(MoodTitleProperty, L10n.ResourcePrefix + CompanionText.TitleKey(Mood));
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PropertyChangedEventManager.AddHandler(
            _motionSettings,
            OnMotionSettingsChanged,
            nameof(SystemMotionSettings.AnimationsEnabled));
        UpdateMotion();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        PropertyChangedEventManager.RemoveHandler(
            _motionSettings,
            OnMotionSettingsChanged,
            nameof(SystemMotionSettings.AnimationsEnabled));
        UpdateMotion();
    }

    private void OnMotionSettingsChanged(object? sender, PropertyChangedEventArgs e) => UpdateMotion();

    private void EnsureArtwork()
    {
        if (Companion == CompanionKind.Codex)
        {
            RemoveArtwork();
            EnsurePet();
            return;
        }

        RemovePet();
        var key = CompanionArtworkKey.Create(
            Companion,
            Mood,
            Pressure,
            AvatarSize,
            CompanionPalette.From(
                (Brush?)GetValue(StateBrushProperty),
                (Brush?)GetValue(LevelBrushProperty),
                (Brush?)GetValue(SecondaryBrushProperty),
                (Brush?)GetValue(BodyBrushProperty)));
        if (_artwork?.Key == key)
        {
            return;
        }

        _player.Stop();
        _artwork = CompanionArtwork.Draw(key);
        CompanionMotionPlayer.Rest(_artwork);
        _character.Child = _artwork.Root;
        ArtworkRevision++;
        UpdateMotion();
    }

    private void RemoveArtwork()
    {
        _player.Stop();
        _artwork = null;
        _character.Child = null;
    }

    private void EnsurePet()
    {
        if (_pet is null)
        {
            _pet = new CodexPetSprite(_time);
            Children.Add(_pet);
        }

        UpdateMotion();
    }

    private void RemovePet()
    {
        if (_pet is null)
        {
            return;
        }

        _pet.Show(CodexPetState.Empty);
        Children.Remove(_pet);
        _pet = null;
    }

    private void UpdateMotion()
    {
        _pet?.Show(new CodexPetState(
            CodexPetSource ?? SharedCodexPetSource,
            Mood,
            CanMove,
            PetRefresh()));
        if (_artwork is null)
        {
            return;
        }

        if (CanMove)
        {
            _player.Play(_artwork, AnimationMode);
        }
        else
        {
            _player.Stop();
        }
    }

    // A still avatar that also asks for reduced motion is a tile in the settings window.
    private CodexPetRefresh PetRefresh()
    {
        if (!_surface.IsActive || !IsMotionAllowed)
        {
            return CodexPetRefresh.Never;
        }

        return ReducedMotion && AnimationMode == MimoAnimationMode.Still
            ? CodexPetRefresh.Once
            : CodexPetRefresh.Repeatedly;
    }

    // The next layout pass draws once, however many of the inputs changed before it.
    private static void OnCharacterChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionAvatar)sender).InvalidateMeasure();

    private static void OnMoodChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var avatar = (CompanionAvatar)sender;
        avatar.ReferToMood();
        avatar.InvalidateMeasure();
    }

    private static void OnPressureChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var avatar = (CompanionAvatar)sender;
        avatar._ring.Pressure = (double)e.NewValue;
        if (CompanionPalette.LevelKey((double)e.OldValue) != CompanionPalette.LevelKey((double)e.NewValue))
        {
            avatar.SetResourceReference(LevelBrushProperty, CompanionPalette.LevelKey((double)e.NewValue));
        }

        avatar.InvalidateMeasure();
    }

    private static void OnAvatarSizeChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var avatar = (CompanionAvatar)sender;
        avatar.Width = (double)e.NewValue;
        avatar.Height = (double)e.NewValue;
        avatar.InvalidateMeasure();
    }

    private static void OnMotionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CompanionAvatar)sender).UpdateMotion();

    private static object CoerceAvatarSize(DependencyObject sender, object value) =>
        Math.Clamp((double)value, SmallestSize, LargestSize);

    private static DependencyProperty Register<T>(
        string name,
        T defaultValue,
        PropertyChangedCallback changed,
        CoerceValueCallback? coerce = null) => DependencyProperty.Register(
            name,
            typeof(T),
            typeof(CompanionAvatar),
            new FrameworkPropertyMetadata(defaultValue, changed, coerce));

    /// <summary>One picture with a name. The parts of the drawing mean nothing to a screen reader.</summary>
    private sealed class AvatarPeer(CompanionAvatar owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string GetClassNameCore() => nameof(CompanionAvatar);

        protected override string GetNameCore() => ((CompanionAvatar)Owner).AccessibleName;

        protected override string GetHelpTextCore() =>
            ((CompanionAvatar)Owner)._pet is { HasPet: false } pet ? pet.MissingText : base.GetHelpTextCore();

        protected override List<AutomationPeer>? GetChildrenCore() => null;
    }
}

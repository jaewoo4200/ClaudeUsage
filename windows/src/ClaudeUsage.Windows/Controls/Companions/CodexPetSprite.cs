using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace ClaudeUsage.Windows.Controls.Companions;

internal enum CodexPetRefresh
{
    Never,

    /// <summary>For a tile that never moves.</summary>
    Once,

    /// <summary>Now and then every few seconds, to follow a new choice in the Codex app.</summary>
    Repeatedly,
}

/// <summary>What the pet does now. A new value replaces the old one completely.</summary>
internal sealed record CodexPetState(
    ICodexPetSource? Source,
    PetMood Mood,
    bool IsAnimated,
    CodexPetRefresh Refresh)
{
    public static CodexPetState Empty { get; } = new(null, PetMood.Waiting, false, CodexPetRefresh.Never);
}

/// <summary>The pet chosen in the Codex app, or the outline of a paw when there is none.</summary>
internal sealed class CodexPetSprite : FrameworkElement
{
    private const double PaddingFraction = 0.08;
    private const double PawFraction = 0.38;
    private const double PawFontSize = 13;
    private const double PawLineWidth = 1.05;
    private static readonly TimeSpan FrameInterval = TimeSpan.FromSeconds(0.16);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);

    public static readonly DependencyProperty PawBrushProperty = DependencyProperty.Register(
        nameof(PawBrush),
        typeof(Brush),
        typeof(CodexPetSprite),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MissingTextProperty = DependencyProperty.Register(
        nameof(MissingText),
        typeof(string),
        typeof(CodexPetSprite),
        new FrameworkPropertyMetadata(
            string.Empty,
            (sender, _) => ((CodexPetSprite)sender).UpdateToolTip()));

    private readonly TimeProvider _time;
    private readonly DispatcherTimer _frameTimer = new() { Interval = FrameInterval };
    private readonly DispatcherTimer _refreshTimer = new() { Interval = RefreshInterval };
    private CodexPetState _state = CodexPetState.Empty;
    private ImageSource? _frame;

    public CodexPetSprite(TimeProvider time)
    {
        _time = time;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        SetResourceReference(PawBrushProperty, "SecondaryTextBrush");
        SetResourceReference(MissingTextProperty, L10n.ResourcePrefix + "codex_pet_missing");
        _frameTimer.Tick += (_, _) => ShowFrame();
        _refreshTimer.Tick += (_, _) => RefreshSource();
    }

    public Brush PawBrush
    {
        get => (Brush)GetValue(PawBrushProperty);
        set => SetValue(PawBrushProperty, value);
    }

    /// <summary>Explains the paw.</summary>
    public string MissingText
    {
        get => (string)GetValue(MissingTextProperty);
        set => SetValue(MissingTextProperty, value);
    }

    public bool HasPet => _frame is not null;

    internal bool IsAnimating => _frameTimer.IsEnabled;

    internal bool IsRefreshing => _refreshTimer.IsEnabled;

    internal ImageSource? CurrentFrame => _frame;

    public void Show(CodexPetState state)
    {
        if (state == _state)
        {
            return;
        }

        var before = _state;
        _state = state;
        if (!ReferenceEquals(before.Source, state.Source))
        {
            Follow(before.Source, state.Source);
        }

        if (before.Refresh != state.Refresh || !ReferenceEquals(before.Source, state.Source))
        {
            RestartRefresh();
        }

        ShowFrame();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        // The transparent square makes the whole avatar react to the mouse, for the tooltip.
        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var size = Math.Min(RenderSize.Width, RenderSize.Height);
        if (_frame is null)
        {
            DrawPaw(drawingContext, size);
            return;
        }

        var available = Math.Max(0, size - 2 * PaddingFraction * size);
        var scale = Math.Min(available / _frame.Width, available / _frame.Height);
        drawingContext.DrawImage(
            _frame,
            CompanionScene.Around(
                new Point(RenderSize.Width / 2, RenderSize.Height / 2),
                _frame.Width * scale,
                _frame.Height * scale));
    }

    private void DrawPaw(DrawingContext drawingContext, double size)
    {
        var scale = PawFraction * size / PawFontSize;
        drawingContext.DrawGeometry(
            null,
            new Pen(PawBrush, PawLineWidth * scale) { LineJoin = PenLineJoin.Round },
            CompanionGlyphs.At(
                CompanionGlyph.Paw,
                new Point(RenderSize.Width / 2, RenderSize.Height / 2),
                scale));
    }

    // The source lives as long as the app. A normal subscription would keep every closed window alive.
    private void Follow(ICodexPetSource? before, ICodexPetSource? after)
    {
        if (before is not null)
        {
            WeakEventManager<ICodexPetSource, EventArgs>.RemoveHandler(
                before,
                nameof(ICodexPetSource.Changed),
                OnSourceChanged);
        }

        if (after is not null)
        {
            WeakEventManager<ICodexPetSource, EventArgs>.AddHandler(
                after,
                nameof(ICodexPetSource.Changed),
                OnSourceChanged);
        }
    }

    private void OnSourceChanged(object? sender, EventArgs e) => ShowFrame();

    private void RestartRefresh()
    {
        _refreshTimer.Stop();
        if (_state.Source is null || _state.Refresh == CodexPetRefresh.Never)
        {
            return;
        }

        RefreshSource();
        if (_state.Refresh == CodexPetRefresh.Repeatedly)
        {
            _refreshTimer.Start();
        }
    }

    private async void RefreshSource()
    {
        if (_state.Source is not { } source)
        {
            return;
        }

        try
        {
            await source.RefreshAsync();
        }
        catch (Exception exception)
        {
            // The last pet stays. The type is enough to find the cause and holds no file names.
            Trace.TraceWarning("The Codex pet could not be refreshed: {0}", exception.GetType().Name);
        }
    }

    private void ShowFrame()
    {
        var time = _state.IsAnimated
            ? TimeSpan.FromSeconds(CompanionClock.SecondsSinceReference(_time.GetUtcNow()))
            : TimeSpan.Zero;
        var frame = _state.Source?.Frame(_state.Mood, time);
        if (!ReferenceEquals(frame, _frame))
        {
            _frame = frame;
            InvalidateVisual();
        }

        _frameTimer.IsEnabled = _state.IsAnimated && frame is not null;
        UpdateToolTip();
    }

    private void UpdateToolTip()
    {
        var text = HasPet ? _state.Source?.PetName : MissingText;
        ToolTip = string.IsNullOrEmpty(text) ? null : text;
    }
}

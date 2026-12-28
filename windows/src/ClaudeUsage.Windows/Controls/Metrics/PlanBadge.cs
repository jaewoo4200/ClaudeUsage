using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>The plan name as each theme draws it. It hides itself while there is no plan.</summary>
public sealed class PlanBadge : Decorator
{
    private const double PillRadius = 11;
    private const double CompactScale = 0.85;
    private const double HeavyTracking = 0.5;

    public static readonly DependencyProperty PlanProperty = DependencyProperty.Register(
        nameof(Plan),
        typeof(string),
        typeof(PlanBadge),
        new FrameworkPropertyMetadata(null, (target, _) => ((PlanBadge)target).Rebuild()));

    public static readonly DependencyProperty IsCompactProperty = DependencyProperty.Register(
        nameof(IsCompact),
        typeof(bool),
        typeof(PlanBadge),
        new FrameworkPropertyMetadata(false, (target, _) => ((PlanBadge)target).Rebuild()));

    public PlanBadge()
    {
        DesignScope.FollowAppTheme(this);
        Rebuild();
    }

    /// <summary>The plan name to show, for example "Max 20×".</summary>
    public string? Plan
    {
        get => (string?)GetValue(PlanProperty);
        set => SetValue(PlanProperty, value);
    }

    /// <summary>
    /// Draws the badge at 85% but keeps the space of the full size, as the macOS widget does.
    /// </summary>
    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == DesignScope.TokensProperty)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        var tokens = DesignScope.GetTokens(this);
        Visibility = string.IsNullOrEmpty(Plan) ? Visibility.Collapsed : Visibility.Visible;
        RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
        RenderTransform = IsCompact ? new ScaleTransform(CompactScale, CompactScale) : Transform.Identity;
        Child = Create(tokens, Plan ?? string.Empty);
    }

    private static Border Create(DesignTokens tokens, string plan) => tokens.Theme switch
    {
        ThemeKind.Daangn or ThemeKind.Donut => Wrap(
            tokens,
            WrappingText(tokens, FontWeights.Bold, plan),
            tokens.AccentMuted,
            new Thickness(10, 4, 10, 4),
            PillRadius),
        ThemeKind.Toss or ThemeKind.Halo => Wrap(
            tokens,
            WrappingText(tokens, FontWeights.SemiBold, plan),
            tokens.AccentMuted,
            new Thickness(8, 3, 8, 3),
            tokens.CornerSmall),
        _ => Wrap(
            tokens,
            HeavyText(tokens, plan),
            tokens.TextPrimary,
            new Thickness(9, 4, 9, 4),
            tokens.CornerSmall),
    };

    private static TextBlock WrappingText(DesignTokens tokens, FontWeight weight, string plan)
    {
        var text = UiText.Create(11, weight, tokens.Accent, plan);
        text.TextWrapping = TextWrapping.Wrap;
        return text;
    }

    private static Border Wrap(
        DesignTokens tokens,
        UIElement text,
        System.Windows.Media.Color background,
        Thickness padding,
        double radius) => new()
        {
            Child = text,
            Padding = padding,
            Background = background.ToBrush(),
            CornerRadius = new CornerRadius(radius),
            // In high contrast the soft background equals the window colour.
            BorderBrush = tokens.IsHighContrast ? tokens.Border.ToBrush() : null,
            BorderThickness = new Thickness(tokens.IsHighContrast ? 1 : 0),
        };

    // macOS writes white text here in both appearances, which is unreadable on the light badge of
    // dark mode. The window background keeps the contrast in both.
    private static TrackedText HeavyText(DesignTokens tokens, string plan) => new(
        plan,
        fontSize: 10,
        HeavyTracking,
        tokens.IsDark || tokens.IsHighContrast ? tokens.Background : tokens.AccentForeground)
    {
        Wraps = true,
    };
}

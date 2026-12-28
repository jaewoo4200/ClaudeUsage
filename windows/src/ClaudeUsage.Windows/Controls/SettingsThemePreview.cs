using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using Orientation = System.Windows.Controls.Orientation;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// A small sample of one theme at 38%, drawn with that theme's own colours in the app's current
/// appearance.
/// </summary>
public sealed class SettingsThemePreview : Border
{
    internal const double SampleUtilization = 38;

    private const string SampleText = "38%";
    private const double SampleWidth = 40;
    private const double SmallestWidth = 56;
    private const double SidePadding = 4;
    private const double BoxHeight = 40;
    private const double BoxCornerRadius = 10;

    public static readonly DependencyProperty ThemeProperty = DependencyProperty.Register(
        nameof(Theme),
        typeof(ThemeKind),
        typeof(SettingsThemePreview),
        new FrameworkPropertyMetadata(ThemeKind.Daangn, (target, _) => ((SettingsThemePreview)target).Rebuild()));

    public static readonly DependencyProperty SampleScaleProperty = DependencyProperty.Register(
        nameof(SampleScale),
        typeof(double),
        typeof(SettingsThemePreview),
        new FrameworkPropertyMetadata(2d, (target, _) => ((SettingsThemePreview)target).Rebuild()));

    public SettingsThemePreview()
    {
        CornerRadius = new CornerRadius(BoxCornerRadius);
        Height = BoxHeight;
        IsHitTestVisible = false;
        Focusable = false;
        DesignScope.FollowAppTheme(this);
        Rebuild();
    }

    public ThemeKind Theme
    {
        get => (ThemeKind)GetValue(ThemeProperty);
        set => SetValue(ThemeProperty, value);
    }

    /// <summary>1 draws the sample 40 wide. The theme list uses 2.</summary>
    public double SampleScale
    {
        get => (double)GetValue(SampleScaleProperty);
        set => SetValue(SampleScaleProperty, value);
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
        var app = DesignScope.GetTokens(this);
        var tokens = app.IsHighContrast
            ? DesignTokens.ResolveHighContrast(Theme, app.IsDark)
            : DesignTokens.Resolve(Theme, app.IsDark);
        Width = Math.Max(SmallestWidth, (SampleWidth * SampleScale) + (2 * SidePadding));
        Background = tokens.BackgroundSecondary.ToBrush();
        var sample = CreateSample(tokens, SampleScale);
        sample.HorizontalAlignment = System.Windows.HorizontalAlignment.Center;
        sample.VerticalAlignment = VerticalAlignment.Center;
        DesignScope.SetTokens(sample, tokens);
        Child = sample;
    }

    private static FrameworkElement CreateSample(DesignTokens tokens, double scale) => tokens.Theme switch
    {
        ThemeKind.Daangn => new UsageRing
        {
            Reading = new GaugeReading(SampleUtilization),
            Width = 18 * scale,
            Height = 18 * scale,
            LineWidth = 2 * scale,
        },
        ThemeKind.Donut => DonutSample(tokens, scale),
        ThemeKind.Halo => new HaloSample(3 * scale, 9 * scale) { Width = SampleWidth * scale, Height = 12 * scale },
        ThemeKind.Aura => new AuraSample(10 * scale) { Width = SampleWidth * scale, Height = 14 * scale },
        _ => BarSample(tokens, scale),
    };

    private static StackPanel BarSample(DesignTokens tokens, double scale) => new()
    {
        Width = SampleWidth * scale,
        Children =
        {
            UiText.Create(9 * scale, FontWeights.Bold, tokens.TextPrimary, SampleText),
            new UsageBar
            {
                Reading = new GaugeReading(SampleUtilization),
                Height = 3 * scale,
                Margin = new Thickness(0, 3 * scale, 0, 0),
            },
        },
    };

    private static StackPanel DonutSample(DesignTokens tokens, double scale)
    {
        var text = GaugeText.Name(SampleText, 10 * scale);
        var label = new GaugeTextElement
        {
            Width = text.Width,
            Height = 18 * scale,
            Margin = new Thickness(4 * scale, 0, 0, 0),
        };
        label.Show(text, SampleText, SampleInk(tokens), fades: false);
        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                new DonutGauge
                {
                    Reading = new GaugeReading(SampleUtilization),
                    Width = 18 * scale,
                    Height = 18 * scale,
                },
                label,
            },
        };
    }

    private static System.Windows.Media.Color SampleInk(DesignTokens tokens) => tokens.IsHighContrast
        ? tokens.TextPrimary
        : GaugePalette.Colors(tokens.Theme, UsageLevels.Of(SampleUtilization), tokens.IsDark).Ink;
}

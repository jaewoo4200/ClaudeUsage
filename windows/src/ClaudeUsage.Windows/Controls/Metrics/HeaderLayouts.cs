using System.Windows;
using System.Windows.Controls;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using MediaBrushes = System.Windows.Media.Brushes;
using Orientation = System.Windows.Controls.Orientation;

namespace ClaudeUsage.Windows.Controls.Metrics;

internal abstract class HeaderLayout
{
    private readonly System.Windows.Controls.Panel? _accessoryHost;
    private readonly UIElement? _accessory;

    protected HeaderLayout(System.Windows.Controls.Panel accessoryHost, UIElement? accessory)
    {
        _accessoryHost = accessoryHost;
        _accessory = accessory;
    }

    public abstract HeaderPanel Root { get; }

    public abstract void Update(ProviderHeaderState state);

    /// <summary>Frees the accessory so that another layout can take it.</summary>
    public void Release() => _accessoryHost?.Children.Remove(_accessory);

    protected static ProviderIcon Icon(UsageProvider provider, double size) => new()
    {
        Provider = ProviderIcon.BrandOf(provider),
        Width = size,
        Height = size,
        VerticalAlignment = VerticalAlignment.Center,
    };
}

/// <summary>Icon, bold name with a status line below it, and the plan badge.</summary>
internal sealed class LegacyHeaderLayout : HeaderLayout
{
    private const double AccessoryGap = 3;
    private const double DotSize = 5;
    private const double MinimumGap = 4;

    private readonly DesignTokens _tokens;
    private readonly PlanBadge _badge;
    private readonly Ellipse _dot = new() { Width = DotSize, Height = DotSize, Margin = new Thickness(0, 0, 5, 0) };
    private readonly TextBlock _status;

    public LegacyHeaderLayout(DesignTokens tokens, UsageProvider provider, bool isCompact, UIElement? accessory)
        : this(tokens, provider, isCompact, accessory, new StackPanel { Orientation = Orientation.Horizontal })
    {
    }

    private LegacyHeaderLayout(
        DesignTokens tokens,
        UsageProvider provider,
        bool isCompact,
        UIElement? accessory,
        StackPanel nameLine)
        : base(nameLine, accessory)
    {
        _tokens = tokens;
        _status = UiText.Create(11, FontWeights.Normal, tokens.TextTertiary);
        _badge = new PlanBadge { IsCompact = isCompact, VerticalAlignment = VerticalAlignment.Center };
        DesignScope.SetTokens(_badge, tokens);
        nameLine.Children.Add(Name(tokens, provider, isCompact));
        if (accessory is FrameworkElement element)
        {
            element.Margin = new Thickness(AccessoryGap, 0, 0, 0);
            nameLine.Children.Add(element);
        }

        var text = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children = { nameLine },
        };
        if (!isCompact)
        {
            _dot.VerticalAlignment = VerticalAlignment.Center;
            _status.TextWrapping = TextWrapping.Wrap;
            text.Children.Add(new DockPanel
            {
                Margin = new Thickness(0, 2, 0, 0),
                Children = { _dot, _status },
            });
        }

        var icon = isCompact && tokens.Theme == ThemeKind.Toss ? null : Icon(provider, isCompact ? 20 : 36);
        if (icon is not null)
        {
            icon.Margin = new Thickness(0, 0, isCompact ? 7 : 10, 0);
        }

        Root = new HeaderPanel(icon, nameLine, text, _badge, MinimumGap);
    }

    public override HeaderPanel Root { get; }

    public override void Update(ProviderHeaderState state)
    {
        _badge.Plan = state.Plan;
        WholeWordText.SetText(_status, state.Status);
        _dot.Fill = (state.IsLoaded ? _tokens.Success : _tokens.TextTertiary).ToBrush();
    }

    private static TextBlock Name(DesignTokens tokens, UsageProvider provider, bool isCompact)
    {
        var name = ProviderHeaderState.NameOf(provider);
        if (!isCompact)
        {
            return UiText.Create(15, FontWeights.Bold, tokens.TextPrimary, name);
        }

        var color = provider == UsageProvider.Claude ? tokens.Accent : tokens.TextPrimary;
        var text = tokens.Theme == ThemeKind.Toss ? name.ToUpperInvariant() : name;
        return UiText.Create(11, FontWeights.ExtraBold, color, text);
    }
}

/// <summary>
/// Icon, large name in the provider's own colour with a small connection dot at its upper right,
/// and the plan in small capitals. The status is the tooltip of the name.
/// </summary>
internal sealed class GaugeHeaderLayout : HeaderLayout
{
    private const double RegularHeight = 28;
    private const double CompactHeight = 18.5;
    private const double DotAboveCapitals = 1;
    private const double PlanTracking = 0.08;
    private const double MinimumGap = 8;

    private readonly DesignTokens _tokens;
    private readonly UsageProvider _provider;
    private readonly GaugeText _name;
    private readonly GaugeTextElement _nameElement;
    private readonly Ellipse? _dot;
    private readonly StackPanel _nameLine;
    private readonly Border _plan = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly double _planSize;
    private string? _shownPlan;

    public GaugeHeaderLayout(DesignTokens tokens, UsageProvider provider, bool isCompact, UIElement? accessory)
        : this(tokens, provider, isCompact, accessory, new StackPanel { Orientation = Orientation.Horizontal })
    {
    }

    private GaugeHeaderLayout(
        DesignTokens tokens,
        UsageProvider provider,
        bool isCompact,
        UIElement? accessory,
        StackPanel nameLine)
        : base(nameLine, accessory)
    {
        _tokens = tokens;
        _provider = provider;
        _nameLine = nameLine;
        _planSize = isCompact ? 9 : 10.5;
        var height = isCompact ? CompactHeight : RegularHeight;
        _name = GaugeText.Name(ProviderHeaderState.NameOf(provider), isCompact ? 14 : 20);
        _nameElement = new GaugeTextElement { Height = height, Width = _name.Width };
        nameLine.Background = MediaBrushes.Transparent;
        nameLine.Margin = new Thickness(isCompact ? 7 : 9, 0, 0, 0);
        nameLine.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        nameLine.Children.Add(_nameElement);
        var top = ((height - _name.CapHeight) / 2) - DotAboveCapitals;
        var gap = isCompact ? 2 : 3;
        if (accessory is FrameworkElement element)
        {
            // The accessory is taller than the line below its top; a negative margin keeps it whole.
            element.Margin = new Thickness(gap, top, 0, -height);
            element.VerticalAlignment = VerticalAlignment.Top;
            nameLine.Children.Add(element);
        }
        else
        {
            var size = isCompact ? 5 : 6;
            _dot = new Ellipse
            {
                Width = size,
                Height = size,
                Margin = new Thickness(gap, top, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
            };
            nameLine.Children.Add(_dot);
        }

        Root = new HeaderPanel(Icon(provider, isCompact ? 18 : 28), nameLine, nameLine, _plan, MinimumGap)
        {
            Height = height,
        };
    }

    public override HeaderPanel Root { get; }

    public override void Update(ProviderHeaderState state)
    {
        var color = _tokens.IsHighContrast
            ? _tokens.TextPrimary
            : GaugePalette.ProviderName(_provider, _tokens.IsDark);
        var accessibleName = state.Status.Length == 0 ? state.Name : $"{state.Name}, {state.Status}";
        _nameElement.Show(_name, accessibleName, color);
        _nameLine.ToolTip = state.Status.Length == 0 ? null : state.Status;
        if (_dot is not null)
        {
            _dot.Fill = (state.IsLoaded ? _tokens.StatusDot : _tokens.TextTertiary).ToBrush();
        }

        if (_shownPlan != state.Plan)
        {
            _shownPlan = state.Plan;
            _plan.Child = string.IsNullOrEmpty(state.Plan)
                ? null
                : new TrackedText(
                    state.Plan.ToUpperInvariant(),
                    _planSize,
                    _planSize * PlanTracking,
                    _tokens.GaugeCaption);
        }
    }
}

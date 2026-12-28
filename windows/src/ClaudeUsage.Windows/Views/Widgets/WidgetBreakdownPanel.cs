using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Services;
using Button = System.Windows.Controls.Button;
using MediaBrushes = System.Windows.Media.Brushes;
using Orientation = System.Windows.Controls.Orientation;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// The Claude weekly mix of a widget with the line above it: a title that opens and closes it, and
/// a pin that keeps it open. It takes no room while Claude reports no mix.
/// </summary>
internal sealed class WidgetBreakdownPanel : StackPanel, IDisposable
{
    private const double PartSpacing = 7;
    private const double TitleSpacing = 5;

    // Lying on its side the chevron needs more room, so the title moves a little when it opens.
    private const double ClosedMarkWidth = 7;
    private const double OpenMarkWidth = 10;
    private const double PinSize = 24;

    private readonly WidgetScope _scope;
    private readonly Button _title = WidgetParts.Button("widget-breakdown-title", new CornerRadius(3));
    private readonly Button _pin = WidgetParts.Button("widget-breakdown-pin", new CornerRadius(5));
    private readonly UsageBreakdownView _mix = new(isCompact: true, includesProvider: false, showsTitle: false)
    {
        Margin = new Thickness(0, PartSpacing, 0, 0),
    };

    private (bool IsOpen, bool IsPinned)? _shown;
    private bool _missedHover;

    public WidgetBreakdownPanel(WidgetScope scope)
    {
        _scope = scope ?? throw new ArgumentNullException(nameof(scope));
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        _title.Click += (_, _) => _scope.Breakdown.Toggle();
        WidgetParts.Describe(_title, "breakdown_toggle_help");
        _pin.Width = PinSize;
        _pin.Height = PinSize;
        _pin.Click += (_, _) => _scope.Breakdown.TogglePin();

        var content = new StackPanel
        {
            Background = MediaBrushes.Transparent,
            Margin = new Thickness(0, WidgetParts.Spacing, 0, 0),
            Children = { CreateHeader(), _mix },
        };
        AutomationProperties.SetAutomationId(content, "widget-breakdown");
        content.MouseEnter += (_, _) => OnHovered();
        Children.Add(WidgetParts.HorizontalDivider());
        Children.Add(content);

        _scope.Store.Changed += OnStoreChanged;
        _scope.Breakdown.Changed += OnPresentationChanged;
        _scope.Interaction.Finished += OnInteractionFinished;
        ShowMix();
        ShowPresentation();
    }

    public void Dispose()
    {
        _scope.Store.Changed -= OnStoreChanged;
        _scope.Breakdown.Changed -= OnPresentationChanged;
        _scope.Interaction.Finished -= OnInteractionFinished;
    }

    private Grid CreateHeader()
    {
        Grid.SetColumn(_pin, 1);
        return new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            Children = { _title, _pin },
        };
    }

    private void ShowMix()
    {
        var breakdown = _scope.Store.ClaudeWeeklyBreakdown;
        Visibility = breakdown is null ? Visibility.Collapsed : Visibility.Visible;
        _mix.Show(breakdown, _scope.Settings.Language);
    }

    private void ShowPresentation()
    {
        var (isOpen, isPinned) = (_scope.Breakdown.IsOpen, _scope.Breakdown.IsPinned);
        if (_shown == (isOpen, isPinned))
        {
            return;
        }

        _shown = (isOpen, isPinned);
        _mix.Visibility = isOpen ? Visibility.Visible : Visibility.Collapsed;
        _title.Content = CreateTitle(isOpen);
        _pin.Content = WidgetGlyphs.Pin(isPinned ? "AccentBrush" : "TertiaryTextBrush", isPinned);
        WidgetParts.Describe(_pin, isPinned ? "widget_breakdown_unpin" : "widget_breakdown_pin");
    }

    private static StackPanel CreateTitle(bool isOpen)
    {
        const string brush = "SecondaryTextBrush";
        var mark = new Grid
        {
            Width = isOpen ? OpenMarkWidth : ClosedMarkWidth,
            Children = { WidgetGlyphs.Disclosure(brush, isOpen) },
        };
        var text = WidgetParts.Text(11, FontWeights.SemiBold, brush);
        text.Margin = new Thickness(TitleSpacing, 0, 0, 0);
        text.SetResourceReference(TextBlock.TextProperty, L10n.ResourcePrefix + "breakdown_claude_title");
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { mark, text } };
    }

    private void OnStoreChanged(object? sender, EventArgs e) => ShowMix();

    private void OnPresentationChanged(object? sender, EventArgs e) => ShowPresentation();

    private void OnHovered()
    {
        _missedHover = _scope.Interaction.IsActive;
        if (!_missedHover)
        {
            _scope.Breakdown.Reveal();
        }
    }

    private void OnInteractionFinished(object? sender, EventArgs e)
    {
        if (_missedHover && IsMouseOver)
        {
            _scope.Breakdown.Reveal();
        }

        _missedHover = false;
    }
}

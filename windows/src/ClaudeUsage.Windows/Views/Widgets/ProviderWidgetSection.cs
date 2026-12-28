using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>
/// Header and limits of one provider in a widget, or what to show instead of the limits. Parts stay
/// in place while the readings change.
/// </summary>
internal sealed class ProviderWidgetSection : StackPanel, IDisposable
{
    private const double HeaderSpacing = 6;
    private const double StatusHeight = 40;
    private static readonly Thickness MessagePadding = new(0, 12, 0, 12);

    private readonly WidgetScope _scope;
    private readonly UsageProvider _provider;
    private readonly double _contentWidth;
    private readonly ProviderHeader _header;
    private readonly Decorator _body = new() { Margin = new Thickness(0, WidgetParts.Spacing, 0, 0) };
    private readonly WidgetBreakdownPanel? _breakdown;
    private readonly GeminiWidgetStatusButton? _geminiStatus;
    private WidgetSectionState? _state;
    private UsageMetricList? _rows;
    private bool _missedHover;

    /// <param name="contentWidth">The width the gauges are drawn for.</param>
    /// <param name="showsBreakdown">Puts the weekly mix below the Claude limits.</param>
    /// <param name="showsHideButton">Puts the button that hides the widget beside the header.</param>
    public ProviderWidgetSection(
        WidgetScope scope,
        UsageProvider provider,
        double contentWidth = GaugeStyle.WidgetWidth,
        bool showsBreakdown = true,
        bool showsHideButton = false)
    {
        _scope = scope ?? throw new ArgumentNullException(nameof(scope));
        _provider = provider;
        _contentWidth = contentWidth;
        _header = new ProviderHeader(scope.Store, provider, MetricDensity.Compact)
        {
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (provider == UsageProvider.Gemini)
        {
            var context = scope.Context;
            _geminiStatus = new GeminiWidgetStatusButton(
                new GeminiStatusContext(context.Store, context.GeminiConnection, context.Actions));
            _header.StatusAccessory = _geminiStatus;
        }

        AutomationProperties.SetAutomationId(this, $"widget-section-{WidgetPositionKeys.For(provider)}");
        Children.Add(CreateHeaderRow(showsHideButton));
        Children.Add(_body);
        if (showsBreakdown && provider == UsageProvider.Claude)
        {
            _breakdown = new WidgetBreakdownPanel(scope);
            Children.Add(_breakdown);
        }

        _scope.Store.Changed += OnStoreChanged;
        _scope.Breakdown.Changed += OnBreakdownChanged;
        _scope.Interaction.Finished += OnInteractionFinished;
        Refresh();
    }

    /// <summary>Whether the connection details of Gemini are shown over the widget.</summary>
    public bool HasOpenDetails => _geminiStatus?.IsOpen == true;

    internal UsageProvider Provider => _provider;

    internal UsageMetricList? Rows => _rows;

    public void Dispose()
    {
        _scope.Store.Changed -= OnStoreChanged;
        _scope.Breakdown.Changed -= OnBreakdownChanged;
        _scope.Interaction.Finished -= OnInteractionFinished;
        _geminiStatus?.CloseDetails();
        _breakdown?.Dispose();
        _header.Dispose();
        RemoveRows();
    }

    private Grid CreateHeaderRow(bool showsHideButton)
    {
        var row = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(), new ColumnDefinition { Width = GridLength.Auto } },
            Children = { _header },
        };
        if (showsHideButton)
        {
            var hide = WidgetHideButton.Create(_scope);
            hide.Margin = new Thickness(HeaderSpacing, 0, 0, 0);
            Grid.SetColumn(hide, 1);
            row.Children.Add(hide);
        }

        return row;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var state = WidgetSectionState.From(_scope.Store, _provider);
        if (state != _state)
        {
            _state = state;
            ShowBody(state);
        }
    }

    private void ShowBody(WidgetSectionState state)
    {
        if (state.Content == WidgetSectionContent.Rows)
        {
            _body.Child = _rows ??= CreateRows();
            return;
        }

        RemoveRows();
        _body.Child = state.Content == WidgetSectionContent.Loading
            ? CreateSpinner()
            : CreateMessage(state);
    }

    private UsageMetricList CreateRows()
    {
        var rows = new UsageMetricList(_scope.Store, _provider, MetricDensity.Compact)
        {
            LayoutWidth = _contentWidth,
            IsBreakdownOpen = _scope.Breakdown.IsOpen,
        };
        rows.BreakdownHovered += OnRowHovered;
        rows.BreakdownToggleRequested += OnToggleRequested;
        return rows;
    }

    private void RemoveRows()
    {
        if (_rows is not { } rows)
        {
            return;
        }

        rows.BreakdownHovered -= OnRowHovered;
        rows.BreakdownToggleRequested -= OnToggleRequested;
        rows.Dispose();
        _rows = null;
    }

    private static ConnectionSpinner CreateSpinner()
    {
        var spinner = new ConnectionSpinner { Margin = MessagePadding };
        spinner.SetResourceReference(ConnectionSpinner.ForegroundProperty, "TertiaryTextBrush");
        return spinner;
    }

    private TextBlock CreateMessage(WidgetSectionState state)
    {
        var message = WidgetParts.Text(11, FontWeights.Normal, state.TextBrush);
        message.TextWrapping = TextWrapping.Wrap;
        WholeWordText.SetText(message, state.Text);
        AutomationProperties.SetAutomationId(message, $"widget-status-{WidgetPositionKeys.For(_provider)}");
        if (state.Content == WidgetSectionContent.Status)
        {
            // As tall as its two lines at most, so that the widget keeps its height between states.
            var padding = (StatusHeight - message.LineHeight) / 2;
            message.Height = StatusHeight;
            message.Padding = new Thickness(0, padding, 0, 0);
            message.TextTrimming = TextTrimming.CharacterEllipsis;
        }
        else
        {
            message.Padding = MessagePadding;
        }

        return message;
    }

    private void OnBreakdownChanged(object? sender, EventArgs e)
    {
        if (_rows is { } rows)
        {
            rows.IsBreakdownOpen = _scope.Breakdown.IsOpen;
        }
    }

    private void OnToggleRequested(object? sender, EventArgs e) => _scope.Breakdown.Toggle();

    private void OnRowHovered(object? sender, EventArgs e)
    {
        _missedHover = _scope.Interaction.IsActive;
        if (!_missedHover)
        {
            _scope.Breakdown.Reveal();
        }
    }

    private void OnInteractionFinished(object? sender, EventArgs e)
    {
        if (_missedHover && _rows?.Rows().Any(row => row is { IsMouseOver: true, Row.Breakdown: not null }) == true)
        {
            _scope.Breakdown.Reveal();
        }

        _missedHover = false;
    }
}

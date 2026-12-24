using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>All services below each other. With one service it is also the single widget.</summary>
internal sealed class StackedWidgetLayout : WidgetLayoutView
{
    internal const double CardWidth = 240;
    internal const double CardPadding = 18;

    private readonly ProviderWidgetSection[] _sections;

    public StackedWidgetLayout(WidgetScope scope, IReadOnlyList<UsageProvider> providers)
        : base(scope)
    {
        ArgumentNullException.ThrowIfNull(providers);
        Width = CardWidth;
        Padding = new Thickness(CardPadding);
        _sections =
        [
            .. providers.Select((provider, index) =>
                new ProviderWidgetSection(scope, provider, showsHideButton: index == 0)),
        ];
        var content = new StackPanel();
        foreach (var section in _sections)
        {
            if (content.Children.Count > 0)
            {
                content.Children.Add(WidgetParts.HorizontalDivider());
                section.Margin = new Thickness(0, WidgetParts.Spacing, 0, 0);
            }

            content.Children.Add(section);
        }

        AddCompanion(content);
        Child = content;
    }

    protected override IEnumerable<ProviderWidgetSection> Sections => _sections;
}

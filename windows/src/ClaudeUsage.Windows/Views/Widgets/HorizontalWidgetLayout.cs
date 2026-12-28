using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>One column per service, and below them the companion beside an overview.</summary>
internal sealed class HorizontalWidgetLayout : WidgetLayoutView
{
    private const double TwoServiceWidth = 480;
    private const double FurtherServiceWidth = 236;
    private const double CardPadding = 16;
    private const double PartSpacing = 10;
    private const double ColumnSpacing = 12;
    private const double DividerWidth = 1;

    /// <summary>One column of the 480 wide widget: 16 around it, and 12 + 1 + 12 in the middle.</summary>
    private const double ColumnContentWidth = 211;

    private readonly List<ProviderWidgetSection> _sections = [];
    private readonly WidgetSummaryView _summary;
    private WidgetBreakdownPanel? _breakdown;

    public HorizontalWidgetLayout(WidgetScope scope, IReadOnlyList<UsageProvider> providers)
        : base(scope)
    {
        ArgumentNullException.ThrowIfNull(providers);
        Width = TwoServiceWidth + (Math.Max(0, providers.Count - 2) * FurtherServiceWidth);
        Padding = new Thickness(CardPadding);

        var hasCompanion = scope.Settings.CompanionEnabled;
        _summary = new WidgetSummaryView(scope, columns: hasCompanion ? 1 : 2)
        {
            VerticalAlignment = VerticalAlignment.Center,
        };
        var bottom = hasCompanion
            ? CreateColumns([CreateWideCompanion(), _summary])
            : CreateColumns([_summary]);
        bottom.Margin = new Thickness(0, PartSpacing, 0, 0);
        Child = new StackPanel
        {
            Children =
            {
                CreateColumns([.. providers.Select(provider => CreateColumn(provider, providers))]),
                WidgetParts.HorizontalDivider(PartSpacing),
                bottom,
            },
        };
    }

    public override bool HasOpenDetails => base.HasOpenDetails || _summary.HasOpenDetails;

    protected override IEnumerable<ProviderWidgetSection> Sections => _sections;

    public override void Dispose()
    {
        base.Dispose();
        _breakdown?.Dispose();
        _summary.Dispose();
    }

    private StackPanel CreateColumn(UsageProvider provider, IReadOnlyList<UsageProvider> providers)
    {
        var section = new ProviderWidgetSection(
            Scope,
            provider,
            ColumnContentWidth,
            showsBreakdown: false,
            showsHideButton: provider == providers[^1]);
        _sections.Add(section);
        var column = new StackPanel { Children = { section } };

        // The Claude column is usually the longest one, so its mix stands below its neighbour.
        if (providers.Contains(UsageProvider.Claude)
            && provider == providers.First(candidate => candidate != UsageProvider.Claude))
        {
            _breakdown = new WidgetBreakdownPanel(Scope);
            column.Children.Add(_breakdown);
        }

        return column;
    }

    private CompanionPanel CreateWideCompanion()
    {
        var companion = CreateCompanion(CompanionPresentationMode.Wide);
        companion.VerticalAlignment = VerticalAlignment.Center;
        return companion;
    }

    /// <summary>
    /// Equally wide columns with a line between them. The columns get whole units, so that the
    /// lines of the upper and the lower half meet.
    /// </summary>
    private Grid CreateColumns(IReadOnlyList<UIElement> parts)
    {
        const double lineSpace = (2 * ColumnSpacing) + DividerWidth;
        var content = Width - (2 * CardPadding) - ((parts.Count - 1) * lineSpace);
        var grid = new Grid();
        for (var index = 0; index < parts.Count; index++)
        {
            if (index > 0)
            {
                Add(WidgetParts.VerticalDivider(), lineSpace);
            }

            Add(parts[index], Edge(index + 1) - Edge(index));
        }

        return grid;

        double Edge(int column) => Math.Ceiling(content * column / parts.Count);

        void Add(UIElement element, double width)
        {
            Grid.SetColumn(element, grid.ColumnDefinitions.Count);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
            grid.Children.Add(element);
        }
    }
}

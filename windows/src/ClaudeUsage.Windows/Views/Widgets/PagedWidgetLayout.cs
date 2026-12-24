using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using Button = System.Windows.Controls.Button;
using Orientation = System.Windows.Controls.Orientation;

namespace ClaudeUsage.Windows.Views.Widgets;

/// <summary>One service at a time, with arrows to go to the previous or next one.</summary>
internal sealed class PagedWidgetLayout : WidgetLayoutView
{
    private const double PageButtonSize = 24;
    private const double DotSize = 6;
    private const double DotSpacing = 6;

    private readonly IReadOnlyList<UsageProvider> _providers;
    private readonly WidgetPageHost _pages;
    private readonly Ellipse[] _dots;
    private readonly TextBlock _name = WidgetParts.Text(10, FontWeights.Bold, "TertiaryTextBrush");

    /// <param name="chosenPage">
    /// The page the user went to last. The first service stands in while this one is not visible.
    /// </param>
    public PagedWidgetLayout(WidgetScope scope, IReadOnlyList<UsageProvider> providers, UsageProvider chosenPage)
        : base(scope)
    {
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        Width = StackedWidgetLayout.CardWidth;
        Padding = new Thickness(StackedWidgetLayout.CardPadding);
        _dots = [.. providers.Select(_ => new Ellipse
        {
            Width = DotSize,
            Height = DotSize,
            Margin = new Thickness(0, 0, DotSpacing, 0),
        })];
        _pages = new WidgetPageHost(scope.Settings) { Margin = new Thickness(0, WidgetParts.Spacing, 0, 0) };
        var content = new StackPanel { Children = { CreateNavigation(), _pages } };
        AddCompanion(content);
        Child = content;
        ChosenPage = chosenPage;
        Page = providers.Contains(chosenPage) ? chosenPage : providers[0];
        _pages.Show(CreatePage(Page), animate: false);
        ShowPosition();
    }

    /// <summary>The service shown now.</summary>
    public UsageProvider Page { get; private set; }

    /// <summary>The service to show again when it is visible, also while another one stands in.</summary>
    public UsageProvider ChosenPage { get; private set; }

    internal WidgetPageHost Pages => _pages;

    protected override IEnumerable<ProviderWidgetSection> Sections => _pages.Sections;

    /// <summary>Goes forward or back, and from the last service to the first one.</summary>
    public void Move(int step)
    {
        var index = _providers.ToList().IndexOf(Page);
        Select(_providers[(((index + step) % _providers.Count) + _providers.Count) % _providers.Count]);
    }

    public void SelectFirst() => Select(_providers[0]);

    public void SelectLast() => Select(_providers[^1]);

    public override void Dispose()
    {
        base.Dispose();
        _pages.Dispose();
    }

    private void Select(UsageProvider page)
    {
        ChosenPage = page;
        if (page == Page)
        {
            return;
        }

        Page = page;
        _pages.Show(CreatePage(page), animate: true);
        ShowPosition();
    }

    private ProviderWidgetSection CreatePage(UsageProvider provider)
    {
        var page = new ProviderWidgetSection(Scope, provider);
        AutomationProperties.SetAutomationId(page, $"widget-page-{WidgetPositionKeys.For(provider)}");
        return page;
    }

    private void ShowPosition()
    {
        for (var index = 0; index < _dots.Length; index++)
        {
            _dots[index].SetResourceReference(
                Shape.FillProperty,
                _providers[index] == Page ? "AccentBrush" : "AccentMutedBrush");
        }

        _name.Text = ProviderHeaderState.NameOf(Page);
    }

    private Grid CreateNavigation()
    {
        var position = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        foreach (var dot in _dots)
        {
            position.Children.Add(dot);
        }

        position.Children.Add(_name);
        var previous = CreatePageButton("widget-previous", "widget_previous_provider", step: -1);
        var next = CreatePageButton("widget-next", "widget_next_provider", step: 1);
        var hide = WidgetHideButton.Create(Scope);
        next.Margin = new Thickness(WidgetParts.Spacing, 0, WidgetParts.Spacing, 0);
        position.Margin = new Thickness(WidgetParts.Spacing, 0, 0, 0);
        var row = new Grid();
        AddColumn(previous, GridLength.Auto);
        AddColumn(position, new GridLength(1, GridUnitType.Star));
        AddColumn(next, GridLength.Auto);
        AddColumn(hide, GridLength.Auto);
        return row;

        void AddColumn(UIElement element, GridLength width)
        {
            Grid.SetColumn(element, row.ColumnDefinitions.Count);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            row.Children.Add(element);
        }
    }

    private Button CreatePageButton(string automationId, string descriptionKey, int step)
    {
        var button = WidgetParts.Button(
            automationId,
            new CornerRadius(PageButtonSize / 2),
            background: "WidgetSecondarySurfaceBrush");
        button.Width = PageButtonSize;
        button.Height = PageButtonSize;
        button.Content = WidgetGlyphs.Chevron("SecondaryTextBrush", pointsRight: step > 0);
        WidgetParts.Describe(button, descriptionKey);
        button.Click += (_, _) => Move(step);
        return button;
    }
}

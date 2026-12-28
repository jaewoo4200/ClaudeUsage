using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>The "Widget" card: layout, separate windows and what the widget shows.</summary>
public sealed class WidgetSettingsModel : SettingsCardModel
{
    public WidgetSettingsModel(AppSettings settings)
        : base(settings)
    {
        Layouts = SettingsChoices.All<WidgetLayoutMode>(
            settings,
            layout => $"widget_layout_{KeyOf(layout)}",
            layout => $"widget_layout_{KeyOf(layout)}_desc");
        SeparateWidgets =
        [
            .. Enum.GetValues<UsageProvider>().Select(provider => new SeparateWidgetSwitch(provider, this)),
        ];
    }

    public IReadOnlyList<SettingsChoice<WidgetLayoutMode>> Layouts { get; }

    /// <summary>One switch per service. The card shows those of the visible services.</summary>
    public IReadOnlyList<SeparateWidgetSwitch> SeparateWidgets { get; }

    /// <summary>With one visible service the widget is a single card, so there is no layout to choose.</summary>
    public bool HasLayoutChoice => Settings.OnlyVisibleProvider is null;

    public string LayoutDescription => Text(HasLayoutChoice
        ? $"widget_layout_{KeyOf(Settings.WidgetLayout)}_desc"
        : "widget_single_service_desc");

    public bool ShowsSeparateWidgets => HasLayoutChoice && Settings.UsesSeparateWindows;

    public string AlwaysOnTopDescription => Text(Settings.WidgetAlwaysOnTop
        ? "always_on_top_on_desc"
        : "always_on_top_off_desc");

    /// <summary>The weekly breakdown is a Claude reading.</summary>
    public bool ShowsBreakdownPin => Settings.ClaudeVisible;

    /// <summary>Spark is a Codex model.</summary>
    public bool ShowsSparkLimits => Settings.CodexVisible;

    protected override void OnChanged()
    {
        foreach (var layout in Layouts)
        {
            layout.NotifyLanguageChanged();
        }

        foreach (var widget in SeparateWidgets)
        {
            widget.NotifyChanged();
        }

        base.OnChanged();
    }

    private static string KeyOf(WidgetLayoutMode layout) => layout switch
    {
        WidgetLayoutMode.Stacked => "stacked",
        WidgetLayoutMode.Horizontal => "horizontal",
        WidgetLayoutMode.Paged => "paged",
        WidgetLayoutMode.Separate => "separate",
        _ => throw new ArgumentOutOfRangeException(nameof(layout), layout, null),
    };
}

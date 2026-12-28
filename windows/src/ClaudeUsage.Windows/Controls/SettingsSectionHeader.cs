using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Gauges;

namespace ClaudeUsage.Windows.Controls;

/// <summary>The small spaced title above each card of the settings window.</summary>
public sealed class SettingsSectionHeader : Decorator
{
    private const double FontSize = 11;
    private const double Tracking = 0.5;

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(SettingsSectionHeader),
        new PropertyMetadata(string.Empty, (target, _) => ((SettingsSectionHeader)target).Rebuild()));

    public SettingsSectionHeader()
    {
        HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
        DesignScope.FollowAppTheme(this);
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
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
        var text = new TrackedText(Text ?? string.Empty, FontSize, Tracking, DesignScope.GetTokens(this).TextTertiary);
        AutomationProperties.SetHeadingLevel(text, AutomationHeadingLevel.Level2);
        Child = text;
    }
}

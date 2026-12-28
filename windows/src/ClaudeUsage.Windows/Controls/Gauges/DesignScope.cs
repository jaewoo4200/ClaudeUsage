using System.Windows;
using System.Windows.Media;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Controls.Gauges;

/// <summary>
/// Carries <see cref="DesignTokens"/> down the element tree. Controls follow the app theme unless
/// their owner sets other tokens, as the theme list in Settings does.
/// </summary>
public static class DesignScope
{
    public static readonly DependencyProperty TokensProperty = DependencyProperty.RegisterAttached(
        "Tokens",
        typeof(DesignTokens),
        typeof(DesignScope),
        new FrameworkPropertyMetadata(
            DesignTokens.Resolve(ThemeKind.Daangn, dark: false),
            FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public static DesignTokens GetTokens(DependencyObject element) =>
        (DesignTokens)element.GetValue(TokensProperty);

    public static void SetTokens(DependencyObject element, DesignTokens tokens) =>
        element.SetValue(TokensProperty, tokens);

    /// <summary>Makes <paramref name="element"/> and its content follow the app theme.</summary>
    internal static void FollowAppTheme(FrameworkElement element) =>
        element.SetResourceReference(TokensProperty, DesignTokens.ResourceKey);
}

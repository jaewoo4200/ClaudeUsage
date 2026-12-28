using System.Windows;
using System.Windows.Controls;
using WpfSize = System.Windows.Size;

namespace ClaudeUsage.Windows.Controls;

/// <summary>A border with half-circle ends at any height.</summary>
public sealed class SettingsPill : Border
{
    protected override WpfSize ArrangeOverride(WpfSize finalSize)
    {
        // A border adds half of its line to the corner radius.
        CornerRadius = new CornerRadius(Math.Max(0, (finalSize.Height - BorderThickness.Top) / 2));
        return base.ArrangeOverride(finalSize);
    }
}

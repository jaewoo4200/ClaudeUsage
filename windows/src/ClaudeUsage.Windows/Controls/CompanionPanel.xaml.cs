using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ClaudeUsage.Windows.ViewModels;
using Binding = System.Windows.Data.Binding;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// The companion of the dropdown or of a widget, filled in from its view model. It takes no space
/// while the companion is switched off.
/// </summary>
/// <remarks>
/// The summary brings its own card. A widget puts the other two layouts on a card of its own.
/// </remarks>
public partial class CompanionPanel : UserControl
{
    private const double SummaryAvatar = 58;
    private const double CompactAvatar = 66;
    private const double WideAvatar = 78;
    private const double CardBorder = 1;
    private const double CardPadding = 10 - CardBorder;
    private const double CardRadius = 8;

    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel),
        typeof(CompanionViewModel),
        typeof(CompanionPanel),
        new FrameworkPropertyMetadata(null, (sender, _) => ((CompanionPanel)sender).FollowViewModel()));

    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout),
        typeof(CompanionPresentationMode),
        typeof(CompanionPanel),
        new FrameworkPropertyMetadata(
            CompanionPresentationMode.Compact,
            (sender, _) => ((CompanionPanel)sender).ApplyLayout()));

    public CompanionPanel()
    {
        InitializeComponent();
        ApplyLayout();
        FollowViewModel();

        // Messages take turns with the clock. A panel that was hidden shows the current one again.
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                ViewModel?.Refresh();
            }
        };
    }

    public CompanionViewModel? ViewModel
    {
        get => (CompanionViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public CompanionPresentationMode Layout
    {
        get => (CompanionPresentationMode)GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    internal CompanionControl Companion => View;

    private void FollowViewModel() => SetBinding(
        VisibilityProperty,
        new Binding(nameof(CompanionViewModel.ShowCompanion))
        {
            Source = ViewModel,
            Converter = new BooleanToVisibilityConverter(),
            FallbackValue = Visibility.Collapsed,
        });

    private void ApplyLayout()
    {
        var isSummary = Layout == CompanionPresentationMode.Summary;
        View.AvatarSize = Layout switch
        {
            CompanionPresentationMode.Summary => SummaryAvatar,
            CompanionPresentationMode.Wide => WideAvatar,
            _ => CompactAvatar,
        };
        View.SetBinding(
            CompanionControl.DetailTextProperty,
            isSummary ? nameof(CompanionViewModel.SummaryDetailText) : nameof(CompanionViewModel.DetailText));
        if (isSummary)
        {
            View.IsMotionAllowed = true;
        }
        else
        {
            View.SetBinding(
                CompanionControl.IsMotionAllowedProperty,
                nameof(CompanionViewModel.IsWidgetMotionAllowed));
        }

        ApplyCard(isSummary);
    }

    private void ApplyCard(bool hasCard)
    {
        Card.Padding = new Thickness(hasCard ? CardPadding : 0);
        Card.BorderThickness = new Thickness(hasCard ? CardBorder : 0);
        Card.CornerRadius = new CornerRadius(hasCard ? CardRadius : 0);
        if (hasCard)
        {
            Card.SetResourceReference(Border.BackgroundProperty, "MetricCardBackgroundBrush");
            Card.SetResourceReference(Border.BorderBrushProperty, "BorderBrush");
        }
        else
        {
            Card.ClearValue(Border.BackgroundProperty);
            Card.ClearValue(Border.BorderBrushProperty);
        }
    }
}

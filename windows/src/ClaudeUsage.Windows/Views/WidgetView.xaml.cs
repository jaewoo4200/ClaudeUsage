using System.ComponentModel;
using System.Windows.Input;
using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views.Widgets;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// The card of one widget window. It follows the settings and the readings by itself and changes
/// its size with them.
/// </summary>
public partial class WidgetView : System.Windows.Controls.UserControl, IDisposable
{
    /// <summary>
    /// The mix stays open this long after the pointer left, for example while it crosses the edge
    /// of a widget that is just changing its size.
    /// </summary>
    internal static readonly TimeSpan ExitDelay = TimeSpan.FromMilliseconds(250);

    private readonly WidgetPanelKind _kind;
    private readonly WidgetScope _scope;
    private readonly DispatcherTimer _exitTimer;
    private WidgetLayoutView _layout;
    private UsageProvider _page = UsageProvider.Claude;
    private bool _isDisposed;

    public WidgetView(SurfaceContext context, WidgetPanelKind kind)
        : this(context, kind, new WidgetInteraction(), () => context.Actions.HideWidget(kind))
    {
    }

    /// <param name="interaction">Written by the window that owns this view.</param>
    /// <param name="hide">What the hide button does.</param>
    internal WidgetView(SurfaceContext context, WidgetPanelKind kind, WidgetInteraction interaction, Action hide)
    {
        ArgumentNullException.ThrowIfNull(context);
        _kind = kind;
        _scope = new WidgetScope(context, new WidgetBreakdownPresentation(context.Settings), interaction, hide);
        InitializeComponent();
        _exitTimer = new DispatcherTimer { Interval = ExitDelay };
        _exitTimer.Tick += (_, _) => OnPointerAway();
        _layout = CreateLayout();
        Card.Child = _layout;
        context.Settings.PropertyChanged += OnSettingChanged;
        interaction.Finished += OnInteractionFinished;
    }

    internal WidgetLayoutView CurrentLayout => _layout;

    internal WidgetBreakdownPresentation Breakdown => _scope.Breakdown;

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _exitTimer.Stop();
        _scope.Context.Settings.PropertyChanged -= OnSettingChanged;
        _scope.Interaction.Finished -= OnInteractionFinished;
        Card.Child = null;
        _layout.Dispose();
        _scope.Breakdown.Dispose();
    }

    /// <summary>The keys that change the page of a paged widget.</summary>
    internal bool HandlePageKey(Key key)
    {
        if (_layout is not PagedWidgetLayout paged)
        {
            return false;
        }

        switch (key)
        {
            case Key.Left:
                paged.Move(-1);
                return true;
            case Key.Right:
                paged.Move(1);
                return true;
            case Key.Home:
                paged.SelectFirst();
                return true;
            case Key.End:
                paged.SelectLast();
                return true;
            default:
                return false;
        }
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _exitTimer.Stop();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_scope.Interaction.IsActive)
        {
            _exitTimer.Start();
        }
    }

    private void OnInteractionFinished(object? sender, EventArgs e)
    {
        if (!IsMouseOver)
        {
            _exitTimer.Start();
        }
    }

    // A panel of this widget lies outside its card, but the user is still at work in the widget.
    private void OnPointerAway()
    {
        if (_layout.HasOpenDetails)
        {
            return;
        }

        _exitTimer.Stop();
        if (!IsMouseOver && !_scope.Interaction.IsActive)
        {
            _scope.Breakdown.DismissAfterExit();
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The same change can close the widget first, and the event still arrives here once.
        if (_isDisposed)
        {
            return;
        }

        switch (e.PropertyName)
        {
            case nameof(AppSettings.Theme):
                _scope.Breakdown.ResetForLayoutChange();
                break;
            case nameof(AppSettings.WidgetLayout):
                _scope.Breakdown.ResetForLayoutChange();
                Rebuild();
                break;
            case nameof(AppSettings.VisibleProviders) when _kind.Provider() is null:
            case nameof(AppSettings.CompanionEnabled):
                Rebuild();
                break;
        }
    }

    private void Rebuild()
    {
        // The chosen page lasts as long as the widget has pages.
        _page = (_layout as PagedWidgetLayout)?.ChosenPage ?? UsageProvider.Claude;
        var replaced = _layout;
        _layout = CreateLayout();
        Card.Child = _layout;
        replaced.Dispose();
    }

    private WidgetLayoutView CreateLayout()
    {
        var settings = _scope.Settings;
        IReadOnlyList<UsageProvider> providers = _kind.Provider() is { } only ? [only] : settings.VisibleProviders;
        return WidgetLayoutView.Create(_scope, settings.WidgetLayout, providers, _page);
    }
}

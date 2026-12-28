using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>
/// One provider in the flyout: a line that separates it from the section above, its header, and
/// its usage rows or the reason why there are none. It follows the store in place, so an open
/// weekly mix and the keyboard focus survive every refresh.
/// </summary>
internal sealed class ProviderSection : StackPanel, IDisposable
{
    private const double SectionSpacing = 16;
    private const double PartSpacing = 12;

    private readonly UsageStore _store;
    private readonly Border _divider = new() { Height = 1, Margin = new Thickness(0, 0, 0, SectionSpacing) };
    private readonly ProviderHeader _header;
    private readonly UsageMetricList _metrics;
    private readonly ProviderNoticeView _notice;
    private bool _isDisposed;

    public ProviderSection(SurfaceContext context, UsageProvider provider)
    {
        ArgumentNullException.ThrowIfNull(context);
        Provider = provider;
        _store = context.Store;
        _divider.SetResourceReference(Border.BackgroundProperty, "SectionDividerBrush");
        _header = new ProviderHeader(_store, provider, MetricDensity.Regular);
        _metrics = AsPart(new UsageMetricList(_store, provider, MetricDensity.Regular));
        _notice = AsPart(new ProviderNoticeView(context.Actions));
        Children.Add(_divider);
        Children.Add(_header);
        Children.Add(_metrics);
        Children.Add(_notice);
        if (provider == UsageProvider.Gemini)
        {
            Children.Add(AsPart(new GeminiConnectionStatus(
                new GeminiStatusContext(_store, context.GeminiConnection, context.Actions))));
        }

        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
        Update();

        // The rows listen to the same event. They subscribed first, so they are up to date here.
        _store.Changed += OnStoreChanged;
    }

    public UsageProvider Provider { get; }

    /// <summary>The line above. The first thing in the flyout has none.</summary>
    public bool HasDivider
    {
        get => _divider.Visibility == Visibility.Visible;
        set => _divider.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }

    internal UsageMetricList Metrics => _metrics;

    /// <summary>What screen readers call this section, for example "Claude, Signed in".</summary>
    internal string AccessibleName { get; private set; } = string.Empty;

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _store.Changed -= OnStoreChanged;
        _metrics.Dispose();
        _header.Dispose();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new SectionPeer(this);

    /// <summary>The gap belongs to the part, so it disappears together with it.</summary>
    private static T AsPart<T>(T element)
        where T : FrameworkElement
    {
        element.Margin = new Thickness(0, PartSpacing, 0, 0);
        return element;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Update();

    private void Update()
    {
        _metrics.Visibility = _metrics.HasRows ? Visibility.Visible : Visibility.Collapsed;
        _notice.Show(ProviderNotice.For(_store, Provider));

        var state = ProviderHeaderState.From(_store, Provider, MetricDensity.Regular);
        var name = $"{state.Name}, {state.Status}";
        if (name == AccessibleName)
        {
            return;
        }

        AccessibleName = name;
        AnnounceName();
    }

    /// <summary>Tells screen readers that a provider was connected, failed and so on.</summary>
    private void AnnounceName()
    {
        if (IsVisible && AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            UIElementAutomationPeer.CreatePeerForElement(this)?
                .RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    private sealed class SectionPeer(ProviderSection owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetClassNameCore() => nameof(ProviderSection);

        protected override string GetNameCore() => ((ProviderSection)Owner).AccessibleName;

        protected override bool IsControlElementCore() => true;

        protected override bool IsContentElementCore() => true;
    }
}

using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using ClaudeUsage.Windows.Controls.Metrics;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// The real flyout with the app's resources and invented readings, shown far off screen without
/// taking the focus. Use it inside <c>WpfTestHost.Run</c>.
/// </summary>
internal sealed class FlyoutTestHost : IDisposable
{
    private readonly SurfaceFixture _fixture;

    public FlyoutTestHost(AppSettings? settings = null, bool highContrast = false)
    {
        _fixture = new SurfaceFixture(
            settings ?? new AppSettings { Language = AppLanguage.English, Appearance = AppearanceMode.Light });
        Window = new FlyoutWindow(_fixture.Context)
        {
            Left = -20_000,
            Top = -20_000,
            ShowActivated = false,
        };
        TokenControlHost.ApplyResources(Window, Settings, highContrast);
    }

    public FlyoutWindow Window { get; }

    public SurfaceFixture Fixture => _fixture;

    public AppSettings Settings => _fixture.Settings;

    public UsageStore Store => _fixture.Store;

    public IReadOnlyList<string> Calls => _fixture.Actions.Calls;

    public nint Handle => new WindowInteropHelper(Window).Handle;

    public ScrollViewer Scroll => Named<ScrollViewer>("FlyoutScroll");

    public FlyoutTestHost Show()
    {
        Window.Show();
        Settle();
        return this;
    }

    public void Settle()
    {
        Window.UpdateLayout();
        Window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
    }

    public T Named<T>(string name)
        where T : FrameworkElement => Assert.IsType<T>(Window.FindName(name), exactMatch: false);

    /// <summary>The control with this automation id, or null when it is hidden or missing.</summary>
    public T? Find<T>(string automationId)
        where T : FrameworkElement => WpfTestHost.Descendants<T>(Window)
        .SingleOrDefault(element => element.IsVisible && AutomationProperties.GetAutomationId(element) == automationId);

    /// <summary>Presses a button like a screen reader does.</summary>
    public void Click(ButtonBase? button)
    {
        Assert.NotNull(button);
        var peer = UIElementAutomationPeer.CreatePeerForElement(button);
        Assert.IsType<IInvokeProvider>(peer.GetPattern(PatternInterface.Invoke), exactMatch: false).Invoke();
        Settle();
    }

    /// <summary>Opens the weekly mix below Claude's 7-day row and returns that row.</summary>
    public UsageMetricRow OpenBreakdown()
    {
        var row = Window.ProviderSections.Sections[0].Metrics.Rows().Single(candidate => candidate.Row.Breakdown is not null);
        row.Row.IsPinned = true;
        Settle();
        return row;
    }

    public void Dispose()
    {
        Window.CloseForExit();
        _fixture.Dispose();
    }
}

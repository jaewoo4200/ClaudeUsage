using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using ClaudeUsage.Windows.Resources.Themes;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// The real settings window far off screen, with the resources that the running app gives it.
/// It follows changes of theme and language like the app does. Create it on the UI thread.
/// </summary>
internal sealed class SettingsWindowHost : IDisposable
{
    private readonly ResourceDictionary _appResources;

    /// <param name="fixture">What the app would give the window.</param>
    /// <param name="services">Defaults to the services of the fixture.</param>
    /// <param name="highContrast">Uses the resources of a Windows contrast theme.</param>
    /// <param name="fullHeight">Lays the whole page out at once, for tests that measure or draw it.</param>
    public SettingsWindowHost(
        SurfaceFixture fixture,
        SettingsWindowServices? services = null,
        bool highContrast = false,
        bool fullHeight = false)
    {
        Fixture = fixture;
        IsHighContrast = highContrast;

        // Without an application object nothing else has made WPF ready to read packed resources.
        _ = Application.Current;
        _appResources = ConnectRendering.Resources(fixture.Settings, highContrast);
        Window = new SettingsWindow(fixture.Context, services ?? fixture.SettingsServices)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20_000,
            Top = -20_000,
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        Window.Resources.MergedDictionaries.Insert(0, _appResources);
        fixture.Settings.PropertyChanged += OnSettingChanged;
        if (fullHeight)
        {
            // A canvas gives the page all the room it wants, however small the screen is.
            WindowWorkAreaSizingBehavior.SetIsEnabled(Window, false);
            var surface = Surface;
            surface.Height = double.NaN;
            Window.Content = null;
            Window.Content = new Canvas { Width = surface.Width, Height = 600, Children = { surface } };
        }

        Window.Show();
        Settle();
    }

    public SurfaceFixture Fixture { get; }

    public SettingsWindow Window { get; }

    public AppSettings Settings => Fixture.Settings;

    public bool IsHighContrast { get; private set; }

    public Grid Surface => (Grid)Window.FindName("SettingsSurface");

    public ScrollViewer Scroll => (ScrollViewer)Window.FindName("SettingsScroll");

    /// <summary>An element by its name in the window or in one of its cards.</summary>
    public T Find<T>(string name)
        where T : FrameworkElement =>
        Assert.Single(WpfTestHost.Descendants<T>(Window), element => element.Name == name);

    public void Settle()
    {
        Window.UpdateLayout();
        Window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
    }

    /// <summary>What the app does when a Windows contrast theme is switched on or off.</summary>
    public void UseContrastTheme(bool isOn)
    {
        IsHighContrast = isOn;
        ThemeResourceManager.ApplyResources(_appResources, Fixture.Settings, isOn);
        Settle();
    }

    /// <summary>Presses a button the way a screen reader does.</summary>
    public void Press(string buttonName)
    {
        var peer = new ButtonAutomationPeer(Find<Button>(buttonName));
        Assert.IsAssignableFrom<IInvokeProvider>(peer.GetPattern(PatternInterface.Invoke)).Invoke();
        Settle();
    }

    /// <summary>Flips a check box or toggle button the way a screen reader does.</summary>
    public ToggleState Toggle(System.Windows.Controls.Primitives.ToggleButton control)
    {
        var peer = UIElementAutomationPeer.CreatePeerForElement(control);
        var toggle = Assert.IsAssignableFrom<IToggleProvider>(peer.GetPattern(PatternInterface.Toggle));
        toggle.Toggle();
        Settle();
        return toggle.ToggleState;
    }

    public void Dispose()
    {
        Fixture.Settings.PropertyChanged -= OnSettingChanged;
        Window.Close();
    }

    private void OnSettingChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppSettings.Theme) or nameof(AppSettings.Appearance) or nameof(AppSettings.Language))
        {
            ThemeResourceManager.ApplyResources(_appResources, Fixture.Settings, IsHighContrast);
        }
    }
}

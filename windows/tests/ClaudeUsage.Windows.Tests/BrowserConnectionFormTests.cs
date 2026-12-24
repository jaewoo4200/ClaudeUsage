using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using ClaudeUsage.Windows.Views;
using static ClaudeUsage.Windows.Tests.ConnectionFixtures;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;

namespace ClaudeUsage.Windows.Tests;

public sealed class BrowserConnectionFormTests
{
    private readonly FakeConnectionSource _source = new()
    {
        OnDiscover = browser => browser == BrowserNames.Firefox ? [FirefoxStore, OtherStore] : [AppStore],
    };

    [Theory]
    [CombinatorialForm]
    public void BothFormsKeepTheirSizeInEveryLanguageAppearanceAndMode(
        BrowserSessionProvider provider,
        AppLanguage language,
        AppearanceMode appearance,
        bool isManual) => ConnectUiThread.Run(async () =>
    {
        var form = Form(provider, Settings(language, appearance), actions: provider == BrowserSessionProvider.Claude
            ? new BrowserConnectionFormActions(Cancel: () => { })
            : new BrowserConnectionFormActions(Disconnect: () => { }, DisableRecovery: () => { }));
        await form.Model.ReloadProfilesAsync();
        form.Model.Manual = isManual;
        form.Model.Consent = true;
        form.Model.Message = new LocalizedMessage("browser_access_denied");
        var host = ConnectRendering.Host(form, Settings(language, appearance));

        Assert.Equal(new System.Windows.Size(470, 560), host.DesiredSize);
        AssertInside(form, ConnectRendering.ById<Button>(form, "browser-connect"));
        AssertInside(form, ConnectRendering.ById<TextBlock>(form, "browser-connection-result"));
        Assert.True(ConnectRendering.Render(host, $"form-{provider}-{language}-{appearance}-{(isManual ? "manual" : "browser")}") > 5_000);
        Assert.Empty(_source.Read);
    });

    [Theory]
    [InlineData(AppLanguage.Korean, AppearanceMode.Light)]
    [InlineData(AppLanguage.Korean, AppearanceMode.Dark)]
    [InlineData(AppLanguage.English, AppearanceMode.Light)]
    [InlineData(AppLanguage.English, AppearanceMode.Dark)]
    public void AConnectedAccountShowsItsRecoveryAndCanStopIt(
        AppLanguage language,
        AppearanceMode appearance) => ConnectUiThread.Run(async () =>
    {
        var settings = Settings(language, appearance);
        var stopped = 0;
        var form = Form(
            BrowserSessionProvider.Gemini,
            settings,
            new BrowserConnectionFormActions(Disconnect: () => { }, DisableRecovery: () => stopped++),
            isApproved: true);
        await form.Model.ReloadProfilesAsync();
        form.Recovery = new BrowserConnectionRecovery(Approved(), "Attempt fixture", "Failure fixture");
        form.Model.Message = new LocalizedMessage("gemini_reconnect_needs_action");
        var host = ConnectRendering.Host(form, settings);

        Assert.Equal(new System.Windows.Size(470, 560), host.DesiredSize);
        var texts = ConnectRendering.Descendants<TextBlock>(form)
            .Where(IsShown)
            .Select(text => text.PlainText())
            .ToArray();
        Assert.Contains(L10n.Format("gemini_reconnect_source", language, "Firefox Profile 2", 2), texts);
        Assert.Contains("Attempt fixture", texts);
        Assert.Contains("Failure fixture", texts);
        Assert.True(ConnectRendering.ById<CheckBox>(form, "gemini-automatic-recovery-consent").IsChecked);
        ConnectRendering.Render(host, $"form-recovery-{language}-{appearance}");
        ConnectRendering.Descendants<ScrollViewer>(form).First().ScrollToEnd();
        host.UpdateLayout();
        ConnectRendering.Render(host, $"form-recovery-{language}-{appearance}-end");

        Click(ConnectRendering.ById<Button>(form, "gemini-disable-recovery"));

        Assert.Equal(1, stopped);
        Assert.False(form.Model.AutomaticRecoveryConsent);
    });

    [Fact]
    public void TheOpenProfileListShowsEveryProfile() => ConnectUiThread.Run(async () =>
    {
        var settings = Settings(AppLanguage.English, AppearanceMode.Dark);
        var form = Form(BrowserSessionProvider.Claude, settings, new BrowserConnectionFormActions());
        var window = new BrowserConnectionWindow(form, settings, "login_browser_session")
        {
            Resources = ConnectRendering.Resources(settings),
            ShowActivated = false,
        };
        window.Show();
        await ConnectUiThread.WaitUntilAsync(() => form.Model.Stores.Count == 2, "the profiles were listed");
        await ConnectUiThread.SettleAsync();
        Assert.Equal((470, 560), (form.ActualWidth, form.ActualHeight));

        var profiles = ConnectRendering.ById<ComboBox>(form, "browser-profile-picker");
        profiles.IsDropDownOpen = true;
        await ConnectUiThread.SettleAsync();

        var popup = (Popup)profiles.Template.FindName("PART_Popup", profiles);
        Assert.Equal(
            ["Firefox Profile 2", "Firefox Other"],
            ConnectRendering.Descendants<ComboBoxItem>(popup.Child)
                .Select(item => ConnectRendering.Descendants<TextBlock>(item).Single().Text));
        ConnectRendering.Render((FrameworkElement)popup.Child, "form-profiles");
        profiles.IsDropDownOpen = false;
        window.Close();
        Assert.Empty(_source.Read);
    });

    [Fact]
    public void TheButtonsStayOnASmallScreen() => ConnectUiThread.Run(() =>
    {
        const double smallWorkArea = 460;
        var settings = Settings(AppLanguage.Korean, AppearanceMode.Light);
        var form = Form(BrowserSessionProvider.Gemini, settings, new BrowserConnectionFormActions());
        form.MaxHeight = BrowserConnectionWindow.FormHeightLimit(smallWorkArea);
        var host = ConnectRendering.Host(form, settings);
        ConnectRendering.Render(host, "form-small-screen");

        var connect = ConnectRendering.ById<Button>(form, "browser-connect");
        var bottom = connect.TranslatePoint(new System.Windows.Point(0, connect.ActualHeight), form).Y;
        Assert.True(form.ActualHeight < smallWorkArea);
        Assert.InRange(bottom, 1, form.ActualHeight);
    });

    [Fact]
    public void HighContrastColoursReachTheForm() => ConnectUiThread.Run(async () =>
    {
        var settings = Settings(AppLanguage.English, AppearanceMode.Light);
        var form = Form(BrowserSessionProvider.Gemini, settings, new BrowserConnectionFormActions(Disconnect: () => { }));
        await form.Model.ReloadProfilesAsync();
        form.Model.Consent = true;
        var host = ConnectRendering.Host(form, settings, highContrast: true);

        Assert.True(ConnectRendering.Render(host, "form-high-contrast") > 5_000);
    });

    [Fact]
    public void ControlsAndModelStayInStep() => ConnectUiThread.Run(async () =>
    {
        _source.ReturnCookies(Cookie("SID"));
        var settings = Settings(AppLanguage.English, AppearanceMode.Light);
        var form = Form(BrowserSessionProvider.Gemini, settings, new BrowserConnectionFormActions());
        var model = form.Model;
        await model.ReloadProfilesAsync();
        ConnectRendering.Host(form, settings);
        var browsers = ConnectRendering.ById<ComboBox>(form, "browser-picker");
        var profiles = ConnectRendering.ById<ComboBox>(form, "browser-profile-picker");
        var consent = ConnectRendering.ById<CheckBox>(form, "browser-one-time-consent");
        var connect = ConnectRendering.ById<Button>(form, "browser-connect");

        Assert.Equal(AppStore, profiles.SelectedItem);
        consent.IsChecked = true;
        Assert.True(connect.IsEnabled);

        browsers.SelectedIndex = 1;
        await ConnectUiThread.WaitUntilAsync(() => !model.Discovering, "the Firefox profiles were listed");
        Assert.Equal(BrowserNames.Firefox, model.Browser);
        Assert.Equal(FirefoxStore, profiles.SelectedItem);
        Assert.False(consent.IsChecked);
        Assert.False(connect.IsEnabled);

        profiles.SelectedItem = OtherStore;
        Assert.Equal(OtherStore, model.SelectedStore);
        consent.IsChecked = true;
        await model.ReloadProfilesAsync();
        Assert.Equal(OtherStore, model.SelectedStore);
        Assert.True(model.Consent);

        Click(connect);
        await ConnectUiThread.WaitUntilAsync(() => !model.Busy, "the connection finished");
        Assert.Equal(OtherStore, Assert.Single(_source.Read));
        Assert.Equal(
            L10n.T("browser_connected", AppLanguage.English),
            ConnectRendering.ById<TextBlock>(form, "browser-connection-result").Text);
    });

    [Fact]
    public void TheTypedSecretIsClearedWithTheModel() => ConnectUiThread.Run(async () =>
    {
        var settings = Settings(AppLanguage.Korean, AppearanceMode.Dark);
        var form = Form(BrowserSessionProvider.Claude, settings, new BrowserConnectionFormActions());
        form.Model.Manual = true;
        ConnectRendering.Host(form, settings);
        var secret = ConnectRendering.ById<PasswordBox>(form, "browser-manual-session-input");
        Assert.Equal("claude.ai sessionKey", AutomationProperties.GetName(secret));

        secret.Password = "not a session";
        form.Model.Consent = true;
        Assert.Equal("not a session", form.Model.Secret);
        await form.Model.ConnectAsync();

        Assert.Empty(secret.Password);
        Assert.Equal(
            L10n.T("browser_no_session", AppLanguage.Korean),
            ConnectRendering.ById<TextBlock>(form, "browser-connection-result").PlainText());

        secret.Password = "another";
        form.Model.Cancel();
        Assert.Empty(secret.Password);
    });

    [Fact]
    public void AnEmptyProfileListSaysSoAndALanguageChangeIsFollowed() => ConnectUiThread.Run(async () =>
    {
        _source.OnDiscover = _ => [];
        var settings = Settings(AppLanguage.English, AppearanceMode.Light);
        var form = Form(BrowserSessionProvider.Claude, settings, new BrowserConnectionFormActions());
        await form.Model.ReloadProfilesAsync();
        form.Model.Message = new LocalizedMessage("browser_no_session");
        var profiles = ConnectRendering.ById<ComboBox>(ConnectRendering.Host(form, settings), "browser-profile-picker");
        Assert.Equal("No profiles found", profiles.Tag);

        settings.Language = AppLanguage.Korean;

        Assert.Equal("프로필 없음", profiles.Tag);
        Assert.Equal(
            L10n.T("browser_no_session", AppLanguage.Korean),
            ConnectRendering.ById<TextBlock>(form, "browser-connection-result").PlainText());
    });

    [Fact]
    public void TheAccountStepperIsARangeForAssistiveTechnology() => ConnectUiThread.Run(() =>
    {
        var settings = Settings(AppLanguage.English, AppearanceMode.Light);
        var form = Form(BrowserSessionProvider.Gemini, settings, new BrowserConnectionFormActions());
        ConnectRendering.Host(form, settings);
        var stepper = ConnectRendering.ById<ConnectionStepper>(form, "gemini-account-index");
        var range = (IRangeValueProvider)UIElementAutomationPeer.CreatePeerForElement(stepper)
            .GetPattern(PatternInterface.RangeValue);

        range.SetValue(8);
        Assert.Equal(8, form.Model.AccountIndex);
        var increase = ConnectRendering.Descendants<RepeatButton>(stepper).First();
        Click(increase);

        Assert.Equal(9, form.Model.AccountIndex);
        Assert.False(increase.IsEnabled);
        Assert.Equal("Google account index: 9", AutomationProperties.GetName(stepper));
    });

    [Fact]
    public void TheSessionStepsAreReadAndCopiedWithoutTheMarksThatHoldTheWordsTogether() => ConnectUiThread.Run(() =>
    {
        var settings = Settings(AppLanguage.Korean, AppearanceMode.Light);
        var form = Form(BrowserSessionProvider.Claude, settings, new BrowserConnectionFormActions());
        form.Model.Manual = true;
        _ = ConnectRendering.Host(form, settings);
        var steps = (System.Windows.Controls.TextBox)form.FindName("SessionSteps");
        var plain = L10n.T("login_session_steps", AppLanguage.Korean);
        System.Windows.IDataObject? copied = null;
        // Cancelling keeps the clipboard of the PC as it is.
        System.Windows.DataObject.AddCopyingHandler(steps, (_, e) =>
        {
            copied = e.DataObject;
            e.CancelCommand();
        });

        steps.SelectAll();
        steps.Copy();
        var peer = UIElementAutomationPeer.CreatePeerForElement(steps);

        Assert.Contains('\u2060', steps.Text);
        Assert.NotNull(copied);
        Assert.Equal(plain, copied.GetData(System.Windows.DataFormats.UnicodeText));
        Assert.Equal(plain, copied.GetData(System.Windows.DataFormats.Text));
        var value = Assert.IsAssignableFrom<IValueProvider>(peer.GetPattern(PatternInterface.Value));
        Assert.Equal(plain, value.Value);
        Assert.True(value.IsReadOnly);
        // The ranges of this pattern would hold the shown text.
        Assert.Null(peer.GetPattern(PatternInterface.Text));
    });

    [Fact]
    public void HelpOpensTheBundledPage() => ConnectUiThread.Run(() =>
    {
        var opened = new List<string>();
        var settings = Settings(AppLanguage.English, AppearanceMode.Light);
        var form = new BrowserConnectionForm(
            Model(BrowserSessionProvider.Gemini), settings, new BrowserConnectionFormActions(), opened.Add);
        form.Model.Manual = true;
        ConnectRendering.Host(form, settings);

        Click(ConnectRendering.ById<Button>(form, "gemini-connection-help"));

        var page = Assert.Single(opened);
        Assert.True(System.IO.File.Exists(page), page);
        Assert.True(System.IO.File.Exists(page.Replace("GeminiConnectionHelp.html", "GeminiCredits.txt", StringComparison.Ordinal)));
    });

    [Fact]
    public void ClosingTheWindowForgetsTheSecretAndTheConsent() => ConnectUiThread.Run(() =>
    {
        var settings = Settings(AppLanguage.English, AppearanceMode.Light);
        var form = Form(BrowserSessionProvider.Gemini, settings, new BrowserConnectionFormActions());
        var window = new BrowserConnectionWindow(form, settings, "gemini_connect");
        Assert.Equal("Connect Gemini", window.Title);
        Assert.Equal(ResizeMode.NoResize, window.ResizeMode);
        settings.Language = AppLanguage.Korean;
        Assert.Equal("Gemini 연결", window.Title);
        form.Model.Manual = true;
        form.Model.Secret = "SID=fixture";
        form.Model.Consent = true;

        window.Close();

        Assert.Empty(form.Model.Secret);
        Assert.False(form.Model.Consent);
    });

    private BrowserConnectionForm Form(
        BrowserSessionProvider provider,
        AppSettings settings,
        BrowserConnectionFormActions actions,
        bool isApproved = false) =>
        new(Model(provider, isApproved), settings, actions, _ => { });

    private BrowserConnectionModel Model(BrowserSessionProvider provider, bool isApproved = false) => new(
        provider,
        _source,
        new BrowserSessionImporter(_source),
        (_, _, _, _) => Task.CompletedTask,
        isApproved ? Approved() : null);

    private static AppSettings Settings(AppLanguage language, AppearanceMode appearance) => new()
    {
        Language = language,
        Appearance = appearance,
        Theme = ThemeKind.Daangn,
    };

    private static void Click(ButtonBase button) =>
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static bool IsShown(FrameworkElement element)
    {
        for (DependencyObject? current = element;
             current is not null;
             current = System.Windows.Media.VisualTreeHelper.GetParent(current))
        {
            if (current is UIElement { Visibility: not Visibility.Visible })
            {
                return false;
            }
        }

        return true;
    }

    private static void AssertInside(FrameworkElement container, FrameworkElement element)
    {
        var bounds = element.TransformToAncestor(container)
            .TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
        Assert.True(
            bounds is { Left: >= 23, Top: >= 23 } && bounds.Right <= 447 && bounds.Bottom <= 537,
            $"{element.Name} is outside the form: {bounds}");
    }

    private sealed class CombinatorialFormAttribute : Xunit.Sdk.DataAttribute
    {
        public override IEnumerable<object[]> GetData(System.Reflection.MethodInfo testMethod) =>
            from provider in Enum.GetValues<BrowserSessionProvider>()
            from language in new[] { AppLanguage.Korean, AppLanguage.English }
            from appearance in new[] { AppearanceMode.Light, AppearanceMode.Dark }
            from isManual in new[] { false, true }
            select new object[] { provider, language, appearance, isManual };
    }
}

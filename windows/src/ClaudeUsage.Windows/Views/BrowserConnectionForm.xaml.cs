using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Views;

/// <summary>What the window around the form does. A missing action hides its button.</summary>
public sealed record BrowserConnectionFormActions(
    Action? Cancel = null,
    Action? Disconnect = null,
    Action? DisableRecovery = null);

/// <summary>What the form says about automatic reconnection.</summary>
/// <param name="Source">The verified approval, which adds its row with a stop button.</param>
/// <param name="AttemptSummary">One localized line about the last automatic attempt.</param>
/// <param name="FailureSummary">One localized line about the last failed read.</param>
public sealed record BrowserConnectionRecovery(
    GeminiRecoverySource? Source = null,
    string? AttemptSummary = null,
    string? FailureSummary = null);

/// <summary>
/// The connection form for Claude and Gemini, 470 x 560, ported from the macOS
/// <c>BrowserConnectionForm</c>. The window that shows it cancels the model when it closes.
/// </summary>
public partial class BrowserConnectionForm : UserControl
{
    // The macOS app shows this text in both languages.
    private const string ClaudeSecretPlaceholder = "claude.ai sessionKey";
    private const string HelpFileName = "GeminiConnectionHelp.html";

    private readonly AppSettings _settings;
    private readonly BrowserConnectionFormActions _actions;
    private readonly Action<string> _openFile;
    private BrowserConnectionRecovery _recovery = new();
    private bool _isShowingModel;

    public BrowserConnectionForm(
        BrowserConnectionModel model,
        AppSettings settings,
        BrowserConnectionFormActions actions)
        : this(model, settings, actions, OpenInDefaultProgram)
    {
    }

    internal BrowserConnectionForm(
        BrowserConnectionModel model,
        AppSettings settings,
        BrowserConnectionFormActions actions,
        Action<string> openFile)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _openFile = openFile ?? throw new ArgumentNullException(nameof(openFile));
        InitializeComponent();
        DataContext = model;
        PropertyChangedEventManager.AddHandler(model, OnModelChanged, string.Empty);
        PropertyChangedEventManager.AddHandler(settings, OnLanguageChanged, nameof(AppSettings.Language));
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        ShowEverything();
    }

    public BrowserConnectionModel Model { get; }

    /// <summary>Updated by the window whenever the connection changes.</summary>
    public BrowserConnectionRecovery Recovery
    {
        get => _recovery;
        set
        {
            _recovery = value ?? throw new ArgumentNullException(nameof(value));
            ShowRecovery();
        }
    }

    private bool IsGemini => Model.Provider == BrowserSessionProvider.Gemini;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current is { } application)
        {
            // The user may have signed in or added a profile in the other program.
            application.Activated -= OnApplicationActivated;
            application.Activated += OnApplicationActivated;
        }

        _ = Model.ReloadProfilesAsync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (System.Windows.Application.Current is { } application)
        {
            application.Activated -= OnApplicationActivated;
        }
    }

    private void OnApplicationActivated(object? sender, EventArgs e) => _ = Model.ReloadProfilesAsync();

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e) => ShowEverything();

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(BrowserConnectionModel.Browser):
            case nameof(BrowserConnectionModel.Stores):
            case nameof(BrowserConnectionModel.SelectedStore):
                ShowPickers();
                break;
            case nameof(BrowserConnectionModel.AccountIndex):
                ShowAccount();
                break;
            case nameof(BrowserConnectionModel.Secret):
                ShowSecret();
                break;
            case nameof(BrowserConnectionModel.Message):
                ShowMessage();
                break;
            case nameof(BrowserConnectionModel.Busy):
            case nameof(BrowserConnectionModel.Discovering):
            case nameof(BrowserConnectionModel.Manual):
                ShowAvailability();
                break;
            default:
                break;
        }
    }

    private void ShowEverything()
    {
        TitleText.Text = IsGemini ? T("gemini_web_subscription") : $"Claude · {T("login_browser_session")}";
        WholeWordText.SetText(PrivacyText, T(IsGemini ? "browser_gemini_privacy" : "browser_claude_privacy"));
        SessionSteps.Show(T("login_session_steps"));
        SecretPlaceholder.Text = IsGemini ? T("gemini_cookie_header") : ClaudeSecretPlaceholder;
        AutomationProperties.SetName(SecretBox, SecretPlaceholder.Text);
        ProfilePicker.Tag = string.Empty;
        SetVisible(AccountRow, IsGemini);
        SetVisible(SessionSteps, !IsGemini);
        SetVisible(HelpButton, IsGemini);
        SetVisible(CancelButton, _actions.Cancel is not null);
        SetVisible(DisconnectButton, _actions.Disconnect is not null);
        ShowPickers();
        ShowAccount();
        ShowSecret();
        ShowMessage();
        ShowAvailability();
        ShowRecovery();
    }

    /// <summary>
    /// Fills both pickers from the model. A list that changes would otherwise clear the selection
    /// in the model through its own selection event.
    /// </summary>
    private void ShowPickers()
    {
        _isShowingModel = true;
        try
        {
            var browsers = Model.Browsers.Select(id => new BrowserChoice(id, BrowserLabel(id))).ToArray();
            if (BrowserPicker.ItemsSource is not IEnumerable<BrowserChoice> shown || !shown.SequenceEqual(browsers))
            {
                BrowserPicker.ItemsSource = browsers;
            }

            BrowserPicker.SelectedItem = browsers.Single(choice => choice.Id == Model.Browser);
            ProfilePicker.ItemsSource = Model.Stores;
            ProfilePicker.SelectedItem = Model.SelectedStore;
            ProfilePicker.Tag = Model.Stores.Count == 0 ? T("browser_no_profiles") : string.Empty;
        }
        finally
        {
            _isShowingModel = false;
        }
    }

    private void ShowAccount()
    {
        AccountText.Text = L10n.Format("gemini_account_index", _settings.Language, Model.AccountIndex);
        AutomationProperties.SetName(AccountStepper, AccountText.Text);
    }

    private void ShowSecret()
    {
        // The box is the only other place that holds the secret, so it is emptied with the model.
        if (Model.Secret.Length == 0 && SecretBox.Password.Length > 0)
        {
            SecretBox.Clear();
        }

        SetVisible(SecretPlaceholder, Model.Secret.Length == 0);
    }

    private void ShowMessage()
    {
        WholeWordText.SetText(ResultText, Model.Message?.Text(_settings.Language));
        SetVisible(ResultText, ResultText.Text.Length > 0);
    }

    private void ShowAvailability()
    {
        ContentPanel.IsEnabled = !Model.Busy;
        ReloadProfilesButton.IsEnabled = !Model.Discovering;
        SetVisible(BusySpinner, Model.Busy);
        SetVisible(AutomaticSection, IsGemini && !Model.Manual);
    }

    private void ShowRecovery()
    {
        var source = _actions.DisableRecovery is null ? null : _recovery.Source;
        SetVisible(RecoveryRow, source is not null);
        if (source is not null)
        {
            WholeWordText.SetText(RecoverySourceText, L10n.Format(
                "gemini_reconnect_source", _settings.Language, source.Label, source.AccountIndex));
            RecoverySourceText.ToolTip = source.Label;
        }

        ShowOptional(RecoveryAttemptText, _recovery.AttemptSummary);
        ShowOptional(RefreshFailureText, _recovery.FailureSummary);
    }

    private void OnBrowserSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_isShowingModel && BrowserPicker.SelectedItem is BrowserChoice choice)
        {
            Model.Browser = choice.Id;
        }
    }

    private void OnProfileSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_isShowingModel)
        {
            Model.SelectedStore = ProfilePicker.SelectedItem as BrowserSessionStore;
        }
    }

    private void OnSecretChanged(object sender, RoutedEventArgs e) => Model.Secret = SecretBox.Password;

    private void OnReloadProfiles(object sender, RoutedEventArgs e) => _ = Model.ReloadProfilesAsync();

    private void OnOpenLogin(object sender, RoutedEventArgs e) => Model.OpenLogin();

    private void OnConnect(object sender, RoutedEventArgs e) => _ = Model.ConnectAsync();

    private void OnCancel(object sender, RoutedEventArgs e) => _actions.Cancel?.Invoke();

    private void OnDisconnect(object sender, RoutedEventArgs e)
    {
        Model.Cancel();
        _actions.Disconnect?.Invoke();
    }

    private void OnDisableRecovery(object sender, RoutedEventArgs e)
    {
        Model.Cancel();
        _actions.DisableRecovery?.Invoke();
    }

    private void OnOpenHelp(object sender, RoutedEventArgs e)
    {
        try
        {
            _openFile(Path.Combine(AppContext.BaseDirectory, "Resources", HelpFileName));
        }
        catch (Exception exception) when (
            exception is Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            // Windows has no browser that can show the page.
            Model.Message = new LocalizedMessage("browser_unavailable");
        }
    }

    private static void OpenInDefaultProgram(string path)
    {
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private string BrowserLabel(string browserId) => browserId switch
    {
        BrowserNames.App => T("browser_app_window"),
        BrowserNames.Firefox => "Firefox",
        _ => browserId,
    };

    private string T(string key) => L10n.T(key, _settings.Language);

    private static void ShowOptional(TextBlock block, string? text)
    {
        WholeWordText.SetText(block, text);
        SetVisible(block, !string.IsNullOrEmpty(text));
    }

    private static void SetVisible(UIElement element, bool isVisible) =>
        element.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;

    private sealed record BrowserChoice(string Id, string Label);
}

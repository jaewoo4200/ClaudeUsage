using System.Windows;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views;

/// <summary>Asks whether to open the release page of a new version. Enter opens, Esc is later.</summary>
public partial class UpdatePromptWindow : Window
{
    private readonly AppSettings _settings;
    private readonly string _installedVersion;
    private readonly AvailableUpdate _update;

    public UpdatePromptWindow(AppSettings settings, string installedVersion, AvailableUpdate update)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _installedVersion = installedVersion ?? throw new ArgumentNullException(nameof(installedVersion));
        _update = update ?? throw new ArgumentNullException(nameof(update));
        InitializeComponent();
        WindowCaption.FollowAppTheme(this);
        AppIcon.Source = AppIconImage.Load();
        ShowTexts();
        _settings.PropertyChanged += OnSettingsChanged;
        Closed += (_, _) => _settings.PropertyChanged -= OnSettingsChanged;
        Loaded += (_, _) => OpenReleaseButton.Focus();
    }

    /// <summary>False when the window was closed in any other way than the default button.</summary>
    public bool OpensRelease { get; private set; }

    private void ShowTexts()
    {
        WholeWordText.SetText(
            HeadingText,
            L10n.Format("updates_available", _settings.Language, _update.DisplayVersion));
        WholeWordText.SetText(
            DetailText,
            L10n.Format("updates_prompt", _settings.Language, _installedVersion, _update.DisplayVersion));
    }

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.Language))
        {
            ShowTexts();
        }
    }

    private void OnOpenRelease(object sender, RoutedEventArgs e)
    {
        OpensRelease = true;
        Close();
    }

    private void OnLater(object sender, RoutedEventArgs e) => Close();
}

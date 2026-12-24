using System.ComponentModel;
using System.Windows;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// The frame around a <see cref="BrowserConnectionForm"/>: fixed size, a close button only.
/// Closing it cancels the form, which forgets the typed secret and both permissions.
/// </summary>
public sealed class BrowserConnectionWindow : Window
{
    // Title bar and borders, and a little space around the window.
    private const double FrameHeight = 48;

    private readonly AppSettings _settings;
    private readonly string _titleKey;

    /// <param name="form">The form to host.</param>
    /// <param name="settings">Supplies the language of the title.</param>
    /// <param name="titleKey">Key in the shared string table.</param>
    public BrowserConnectionWindow(BrowserConnectionForm form, AppSettings settings, string titleKey)
    {
        Form = form ?? throw new ArgumentNullException(nameof(form));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _titleKey = titleKey ?? throw new ArgumentNullException(nameof(titleKey));
        form.MaxHeight = FormHeightLimit(SystemParameters.WorkArea.Height);
        Content = form;
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "WindowBackgroundBrush");
        WindowCaption.FollowAppTheme(this);
        PropertyChangedEventManager.AddHandler(settings, OnLanguageChanged, nameof(AppSettings.Language));
        ShowTitle();
    }

    public BrowserConnectionForm Form { get; }

    /// <summary>
    /// Keeps the buttons at the bottom of the form on a small or strongly scaled screen. The
    /// middle part of the form scrolls, so it can be lower than usual.
    /// </summary>
    internal static double FormHeightLimit(double workAreaHeight) =>
        Math.Max(FrameHeight, workAreaHeight - FrameHeight);

    protected override void OnClosed(EventArgs e)
    {
        PropertyChangedEventManager.RemoveHandler(
            _settings, OnLanguageChanged, nameof(AppSettings.Language));
        Form.Model.Cancel();
        base.OnClosed(e);
    }

    private void OnLanguageChanged(object? sender, PropertyChangedEventArgs e) => ShowTitle();

    private void ShowTitle() => Title = L10n.T(_titleKey, _settings.Language);
}

using System.Windows;
using ClaudeUsage.Windows.Resources.Themes;
using WpfMessageBox = System.Windows.MessageBox;

namespace ClaudeUsage.Windows.Composition;

/// <summary>The few message boxes of the app. Texts are <c>Strings.*.xaml</c> keys.</summary>
internal sealed class AppDialogs(Func<Window?> findOwner)
{
    public void Warn(string titleKey, string detailKey) => Show(titleKey, detailKey, MessageBoxImage.Warning);

    public void Fail(string titleKey, string detailKey) => Show(titleKey, detailKey, MessageBoxImage.Error);

    /// <returns>True when the user agreed. "No" is preselected.</returns>
    public bool Confirm(string titleKey, string detailKey)
    {
        const MessageBoxButton buttons = MessageBoxButton.YesNo;
        const MessageBoxImage image = MessageBoxImage.Warning;
        const MessageBoxResult preselected = MessageBoxResult.No;
        var (title, detail) = (Text(titleKey), Text(detailKey));
        var answer = findOwner() is { } owner
            ? WpfMessageBox.Show(owner, detail, title, buttons, image, preselected)
            : WpfMessageBox.Show(detail, title, buttons, image, preselected);
        return answer == MessageBoxResult.Yes;
    }

    private void Show(string titleKey, string detailKey, MessageBoxImage image)
    {
        var (title, detail) = (Text(titleKey), Text(detailKey));
        _ = findOwner() is { } owner
            ? WpfMessageBox.Show(owner, detail, title, MessageBoxButton.OK, image)
            : WpfMessageBox.Show(detail, title, MessageBoxButton.OK, image);
    }

    private static string Text(string key) => ThemeResourceManager.GetString(key, key);
}

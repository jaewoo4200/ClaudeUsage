using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace ClaudeUsage.Windows.Services;

internal sealed record ToastMessage(string Xml, string Tag, string Group);

/// <summary>The part of the Windows notification API the app uses.</summary>
internal interface IToastPlatform
{
    /// <exception cref="Exception">Any WinRT failure, with the original HRESULT.</exception>
    NotificationSetting ReadSetting();

    /// <param name="message">What to show.</param>
    /// <param name="activated">Called on a worker thread when the user clicks the toast.</param>
    /// <param name="failed">Called on a worker thread with an HRESULT.</param>
    /// <exception cref="Exception">Any WinRT failure, with the original HRESULT.</exception>
    void Show(ToastMessage message, Action activated, Action<int> failed);
}

/// <param name="appUserModelId">Null uses the identity of the MSIX package.</param>
internal sealed class WindowsToastPlatform(string? appUserModelId) : IToastPlatform
{
    /// <summary>The notification centre keeps at most this many toasts of one app.</summary>
    private const int MaximumKeptToasts = 20;

    private readonly object _gate = new();

    // Events of a collected toast are lost, so a later click in the notification centre
    // reaches the app only while the object is kept.
    private readonly Queue<ToastNotification> _shown = new();

    public NotificationSetting ReadSetting() => CreateNotifier().Setting;

    public void Show(ToastMessage message, Action activated, Action<int> failed)
    {
        var document = new XmlDocument();
        document.LoadXml(message.Xml);
        var toast = new ToastNotification(document)
        {
            Tag = message.Tag,
            Group = message.Group,
        };
        toast.Activated += (_, _) => activated();
        toast.Failed += (_, args) => failed(args.ErrorCode.HResult);
        Keep(toast);
        CreateNotifier().Show(toast);
    }

    private ToastNotifier CreateNotifier() => appUserModelId is null
        ? ToastNotificationManager.CreateToastNotifier()
        : ToastNotificationManager.CreateToastNotifier(appUserModelId);

    private void Keep(ToastNotification toast)
    {
        lock (_gate)
        {
            _shown.Enqueue(toast);
            if (_shown.Count > MaximumKeptToasts)
            {
                _shown.Dequeue();
            }
        }
    }
}

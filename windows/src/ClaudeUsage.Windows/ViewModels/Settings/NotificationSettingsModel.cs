using System.ComponentModel;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>The "Notifications" card: usage alerts and the check for a new version.</summary>
public sealed class NotificationSettingsModel : SettingsCardModel
{
    public NotificationSettingsModel(SurfaceContext context, SettingsWindowServices services)
        : base((context ?? throw new ArgumentNullException(nameof(context))).Settings)
    {
        ArgumentNullException.ThrowIfNull(services);
        Actions = context.Actions;
        Notifications = services.Notifications;
        Updates = services.Updates;
        Notifications.PropertyChanged += OnServiceChanged;
        Updates.PropertyChanged += OnServiceChanged;
    }

    public IAppActions Actions { get; }

    public UsageNotificationService Notifications { get; }

    public UpdateChecker Updates { get; }

    public bool CanRequestPermission => !Notifications.IsBusy;

    public bool CanCheckForUpdates => !Updates.IsChecking;

    public bool HasAvailableUpdate => Updates.AvailableUpdate is not null;

    protected override void Unsubscribe()
    {
        Notifications.PropertyChanged -= OnServiceChanged;
        Updates.PropertyChanged -= OnServiceChanged;
    }

    private void OnServiceChanged(object? sender, PropertyChangedEventArgs e) => OnChanged();
}

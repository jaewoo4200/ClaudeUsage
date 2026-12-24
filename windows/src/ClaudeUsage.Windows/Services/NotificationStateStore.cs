using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text.Json;
using ClaudeUsage.Core.Notifications;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Keeps what the user was already told, so a restart does not repeat an alert. It is a separate
/// file from the settings because it changes with every refresh while alerts are on.
/// </summary>
public sealed class NotificationStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public NotificationStateStore(string? path = null) => StoragePath = Path.GetFullPath(
        path ?? Path.Combine(SettingsStore.SettingsDirectory, "notification-state.json"));

    public string StoragePath { get; }

    /// <summary>A missing or unreadable file starts over with nothing remembered.</summary>
    public UsageAlertState Load()
    {
        try
        {
            return File.Exists(StoragePath)
                ? WithoutGaps(JsonSerializer.Deserialize<UsageAlertState>(
                    File.ReadAllBytes(StoragePath),
                    JsonOptions))
                : UsageAlertState.Empty;
        }
        catch (Exception exception) when (exception is JsonException || IsFileFailure(exception))
        {
            Debug.WriteLine($"Notification state could not be read: {exception.GetType().Name}");
            return UsageAlertState.Empty;
        }
    }

    /// <summary>
    /// Replaces the file. A failure is only logged: the worst result is one repeated alert
    /// after a restart.
    /// </summary>
    public void Save(UsageAlertState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var temporaryPath = StoragePath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StoragePath)!);
            File.WriteAllBytes(temporaryPath, JsonSerializer.SerializeToUtf8Bytes(state, JsonOptions));
            File.Move(temporaryPath, StoragePath, overwrite: true);
        }
        catch (Exception exception) when (IsFileFailure(exception))
        {
            Debug.WriteLine($"Notification state could not be saved: {exception.GetType().Name}");
        }
    }

    private static UsageAlertState WithoutGaps(UsageAlertState? state) => new(
        PresentEntries(state?.Counters),
        PresentEntries(state?.Failures));

    // A hand-edited or damaged file can contain null where the type promises a value.
    private static ImmutableDictionary<string, T> PresentEntries<T>(ImmutableDictionary<string, T>? entries)
        where T : class =>
        entries is null
            ? ImmutableDictionary<string, T>.Empty
            : entries.RemoveRange(entries.Where(entry => entry.Value is null).Select(entry => entry.Key));

    private static bool IsFileFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or SecurityException;
}

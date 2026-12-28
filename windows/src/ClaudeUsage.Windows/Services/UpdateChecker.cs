using System.ComponentModel;
using System.Diagnostics;
using ClaudeUsage.Core.Updates;

namespace ClaudeUsage.Windows.Services;

public enum UpdateCheckStatus
{
    NotChecked,
    Checking,
    Current,
    Available,
    Failed,
}

/// <summary>Tells the user about a new version. Only one question is open at a time.</summary>
public interface IUpdatePrompt
{
    /// <returns>True when the user wants to open the release page.</returns>
    Task<bool> AskAsync(string installedVersion, AvailableUpdate update);

    /// <summary>Brings the open question to the front.</summary>
    void Activate();
}

/// <summary>The parts <see cref="UpdateChecker"/> drives.</summary>
/// <param name="Feed">Reads the published releases.</param>
/// <param name="Prompt">Asks the user.</param>
/// <param name="OpenReleasePage">Opens a checked https address in the browser.</param>
/// <param name="SaveSettings">Writes the settings file after a check or a prompt was recorded.</param>
public sealed record UpdateCheckerServices(
    IReleaseFeed Feed,
    IUpdatePrompt Prompt,
    Action<Uri> OpenReleasePage,
    Action SaveSettings);

/// <summary>
/// Looks for a newer Windows release once a day while the user allows it, or when asked,
/// ported from the macOS <c>UpdateChecker</c>. It never downloads or installs anything.
/// </summary>
/// <remarks>UI thread only. Awaits return there.</remarks>
public sealed class UpdateChecker : INotifyPropertyChanged, IDisposable
{
    /// <summary>How often the app looks whether the daily check is due.</summary>
    internal static readonly TimeSpan LoopInterval = TimeSpan.FromHours(1);

    private static readonly TimeSpan AutomaticInterval = TimeSpan.FromHours(24);
    private static readonly PropertyChangedEventArgs EveryProperty = new(string.Empty);

    private readonly AppSettings _settings;
    private readonly UpdateCheckerServices _services;
    private readonly TimeProvider _time;
    private readonly CancellationTokenSource _lifetime = new();
    private bool _isStarted;
    private bool _isPresenting;
    private bool _isDisposed;

    public UpdateChecker(
        AppSettings settings,
        UpdateCheckerServices services,
        string? installedVersion = null,
        TimeProvider? time = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _time = time ?? TimeProvider.System;
        InstalledVersion = installedVersion ?? AppVersion.Current;
        _settings.PropertyChanged += OnSettingsChanged;
    }

    /// <summary>Raised without a property name: every property may have changed.</summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    public string InstalledVersion { get; }

    public UpdateCheckStatus Status { get; private set; }

    public bool IsChecking => Status == UpdateCheckStatus.Checking;

    /// <summary>The newer release that was found last. A failed check does not remove it.</summary>
    public AvailableUpdate? AvailableUpdate { get; private set; }

    /// <summary>Empty until the first check.</summary>
    public string StatusText => Status switch
    {
        UpdateCheckStatus.Checking => Text("updates_checking"),
        UpdateCheckStatus.Current => Text("updates_current"),
        UpdateCheckStatus.Failed => Text("updates_error"),
        UpdateCheckStatus.Available => AvailableText ?? string.Empty,
        _ => string.Empty,
    };

    /// <summary>Label of the button that reopens the question. Null hides the button.</summary>
    public string? AvailableText => AvailableUpdate is { } update
        ? L10n.Format("updates_available", _settings.Language, update.DisplayVersion)
        : null;

    /// <summary>Checks now when a daily check is due, then looks again every hour.</summary>
    public void Start()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (_isStarted)
        {
            return;
        }

        _isStarted = true;
        _ = RunAsync(_lifetime.Token);
    }

    /// <param name="manual">
    /// The user asked: ignores the daily limit and shows a version that was already offered.
    /// </param>
    public async Task CheckAsync(bool manual)
    {
        var now = _time.GetUtcNow();
        if (_isDisposed || IsChecking || (!manual && !IsAutomaticCheckDue(now)))
        {
            return;
        }

        SetResult(UpdateCheckStatus.Checking, AvailableUpdate);

        // Recorded before the request, so a failure also waits a day.
        _settings.UpdateLastAttempt = now;
        _services.SaveSettings();
        var (status, update) = await FindUpdateAsync();
        if (_isDisposed)
        {
            return;
        }

        SetResult(status, update);
        if (status == UpdateCheckStatus.Available
            && update is not null
            && (manual || IsNewToUser(update)))
        {
            await PresentAsync(update);
        }
    }

    /// <summary>Asks again about the update that was found. Does nothing when there is none.</summary>
    public Task PresentAsync() =>
        AvailableUpdate is { } update ? PresentAsync(update) : Task.CompletedTask;

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _settings.PropertyChanged -= OnSettingsChanged;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private bool IsAutomaticCheckDue(DateTimeOffset now) =>
        _settings.AutomaticUpdateChecks
        && !(now - _settings.UpdateLastAttempt < AutomaticInterval);

    /// <summary>An automatic check mentions each version once.</summary>
    private bool IsNewToUser(AvailableUpdate update) =>
        _settings.AutomaticUpdateChecks
        && !string.Equals(_settings.UpdatePromptedVersion, update.Tag, StringComparison.Ordinal);

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await CheckAsync(manual: false);
                await Task.Delay(LoopInterval, _time, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The app is closing.
        }
    }

    /// <summary>A failure of any kind keeps the release that was found earlier.</summary>
    private async Task<(UpdateCheckStatus Status, AvailableUpdate? Update)> FindUpdateAsync()
    {
        try
        {
            var releases = await _services.Feed.FetchAsync(_lifetime.Token);
            var update = WindowsReleaseSelector.FindUpdate(releases, InstalledVersion);
            return (update is null ? UpdateCheckStatus.Current : UpdateCheckStatus.Available, update);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Update check failed: {exception.GetType().Name}");
            return (UpdateCheckStatus.Failed, AvailableUpdate);
        }
    }

    private async Task PresentAsync(AvailableUpdate update)
    {
        if (_isPresenting)
        {
            _services.Prompt.Activate();
            return;
        }

        _isPresenting = true;
        try
        {
            _settings.UpdatePromptedVersion = update.Tag;
            _services.SaveSettings();
            if (await _services.Prompt.AskAsync(InstalledVersion, update))
            {
                _services.OpenReleasePage(update.ReleasePage);
            }
        }
        finally
        {
            _isPresenting = false;
        }
    }

    private void SetResult(UpdateCheckStatus status, AvailableUpdate? update)
    {
        Status = status;
        AvailableUpdate = update;
        PropertyChanged?.Invoke(this, EveryProperty);
    }

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppSettings.AutomaticUpdateChecks) when _isStarted && _settings.AutomaticUpdateChecks:
                _ = CheckAsync(manual: false);
                break;
            case nameof(AppSettings.Language):
                PropertyChanged?.Invoke(this, EveryProperty);
                break;
        }
    }

    private string Text(string key) => L10n.T(key, _settings.Language);
}

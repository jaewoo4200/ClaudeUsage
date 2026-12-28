using System.Windows;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views;

/// <summary>
/// Shows the update question in its own window. It is not modal, so widgets and the dropdown
/// keep working while it waits.
/// </summary>
/// <param name="settings">Language of the texts.</param>
/// <param name="findOwner">
/// The settings window when it is open. Without one the question is centred on the screen and
/// stays on top, because the app has no other window it could belong to.
/// </param>
public sealed class WindowUpdatePrompt(AppSettings settings, Func<Window?> findOwner) : IUpdatePrompt
{
    private UpdatePromptWindow? _window;

    public Task<bool> AskAsync(string installedVersion, AvailableUpdate update)
    {
        if (_window is not null)
        {
            throw new InvalidOperationException("An update question is already open.");
        }

        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = Create(installedVersion, update);
        window.Closed += (_, _) =>
        {
            _window = null;
            answer.TrySetResult(window.OpensRelease);
        };
        _window = window;
        window.Show();
        window.Activate();
        return answer.Task;
    }

    public void Activate()
    {
        if (_window is { } window)
        {
            WindowActivationPolicy.RestoreAndActivate(window);
        }
    }

    internal UpdatePromptWindow Create(string installedVersion, AvailableUpdate update)
    {
        var window = new UpdatePromptWindow(settings, installedVersion, update);
        if (findOwner() is { IsVisible: true } owner)
        {
            window.Owner = owner;
            window.ShowInTaskbar = false;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            window.Topmost = true;
        }

        return window;
    }
}

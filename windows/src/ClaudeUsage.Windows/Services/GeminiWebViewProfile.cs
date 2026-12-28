using System.IO;
using ClaudeUsage.Core.Browser;
using Microsoft.Web.WebView2.Core;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// The app's own browser profile for Gemini. It holds a Google session, so it stays on disk only
/// while the user allows automatic reconnection; a marker beside it records that.
/// </summary>
/// <param name="folder">The WebView2 user data folder.</param>
/// <param name="createEnvironment">Starts the browser with that folder.</param>
internal sealed class GeminiWebViewProfile(
    string folder,
    Func<string, Task<CoreWebView2Environment>> createEnvironment)
{
    private const int DeleteAttempts = 8;

    private readonly SemaphoreSlim _use = new(1, 1);

    internal GeminiWebViewProfile()
        : this(DefaultFolder, WebViewEnvironment.CreateAsync)
    {
    }

    internal static string DefaultFolder { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ClaudeUsage",
        "WebView2",
        BrowserNames.AppProfile);

    internal string Folder => folder;

    internal bool Exists => Directory.Exists(folder);

    private string KeepMarker => folder + ".keep";

    /// <summary>Waits until no other part of the app uses the profile. Dispose to release it.</summary>
    internal async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken)
    {
        await _use.WaitAsync(cancellationToken);
        return new Lease(_use);
    }

    /// <summary>Call this only while holding the profile, and on the UI thread.</summary>
    internal Task<CoreWebView2Environment> OpenAsync() => createEnvironment(folder);

    /// <summary>Keeps the sign-in after an approved connection, so a renewal can use it.</summary>
    /// <returns>False when the marker could not be written. The next start then deletes the profile.</returns>
    internal bool Keep()
    {
        try
        {
            File.WriteAllBytes(KeepMarker, []);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Deletes a profile that no approval covers.</summary>
    internal Task<bool> DeleteUnlessKeptAsync() =>
        File.Exists(KeepMarker) ? Task.FromResult(true) : DeleteAsync();

    /// <summary>Signs the app's browser out by removing everything it stored.</summary>
    /// <returns>False when data is left. The next start tries again.</returns>
    internal async Task<bool> DeleteAsync()
    {
        using var lease = await AcquireAsync(CancellationToken.None);
        RemoveMarker();
        if (await BrowserFolderCleanup.DeleteAsync(folder, DeleteAttempts))
        {
            return true;
        }

        await ClearBrowsingDataAsync();
        return await BrowserFolderCleanup.DeleteAsync(folder, DeleteAttempts);
    }

    /// <summary>Empties the profile through the browser when its files cannot be removed.</summary>
    private async Task ClearBrowsingDataAsync()
    {
        CoreWebView2Controller? controller = null;
        try
        {
            var environment = await OpenAsync();
            controller = await environment.CreateCoreWebView2ControllerAsync(GeminiHiddenPage.MessageOnlyParent);
            await controller.CoreWebView2.Profile.ClearBrowsingDataAsync();
        }
        catch (Exception exception) when (WebViewFailure.IsExpected(exception))
        {
            // The caller deletes the folder once more and reports what is left.
        }
        finally
        {
            controller?.Close();
        }
    }

    private void RemoveMarker()
    {
        try
        {
            File.Delete(KeepMarker);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An empty marker holds nothing private. The profile itself is deleted next.
        }
    }

    private sealed class Lease(SemaphoreSlim use) : IDisposable
    {
        private SemaphoreSlim? _use = use;

        public void Dispose() => Interlocked.Exchange(ref _use, null)?.Release();
    }
}

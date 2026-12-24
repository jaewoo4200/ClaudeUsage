using System.Windows.Threading;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Windows.Views;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Everything the app needs to connect a session from another browser: the app's own Gemini
/// sign-in window and Firefox. Create one on the UI thread and keep it until the app ends.
/// </summary>
public sealed class BrowserSessionServices
{
    private readonly AppSettings _settings;
    private readonly GeminiWebViewProfile _profile;
    private readonly GeminiSignIn _signIn;
    private readonly FirefoxCookieReader _firefoxReader;

    public BrowserSessionServices(AppSettings settings)
        : this(
            settings,
            new GeminiWebViewProfile(),
            new FirefoxProfileCatalog(FirefoxProfileCatalog.DefaultRoots),
            new FirefoxCookieReader(FirefoxCookieReader.DefaultCopyRoot),
            new FirefoxLauncher())
    {
    }

    internal BrowserSessionServices(
        AppSettings settings,
        GeminiWebViewProfile profile,
        FirefoxProfileCatalog firefoxProfiles,
        FirefoxCookieReader firefoxReader,
        FirefoxLauncher firefoxLauncher)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        _firefoxReader = firefoxReader ?? throw new ArgumentNullException(nameof(firefoxReader));
        _signIn = new GeminiSignIn(profile, settings);
        var dispatcher = Dispatcher.CurrentDispatcher;
        var renewal = new GeminiSilentRenewal(
            cancellationToken => GeminiHiddenPage.OpenAsync(profile, cancellationToken),
            TimeProvider.System);
        Source = new CompositeBrowserSessionSource(
            new Dictionary<string, IBrowserSessionSource>(StringComparer.Ordinal)
            {
                [BrowserNames.App] = new GeminiWebViewSource(
                    profile,
                    _signIn,
                    renewal,
                    read => dispatcher.CheckAccess() ? read() : dispatcher.InvokeAsync(read).Task.Unwrap(),
                    () => L10n.T("browser_app_window", settings.Language)),
                [BrowserNames.Firefox] = new FirefoxSessionSource(
                    firefoxProfiles, firefoxReader, firefoxLauncher),
            },
            defaultLoginBrowser: BrowserNames.Firefox);
        Importer = new BrowserSessionImporter(Source);
    }

    /// <summary>Lists profiles and opens sign-in pages.</summary>
    public IBrowserSessionSource Source { get; }

    /// <summary>Reads a session after consent. Automatic reconnection uses the same one.</summary>
    public IBrowserSessionImporter Importer { get; }

    /// <summary>
    /// Removes what an earlier run could not: copied Firefox databases, and a Google sign-in that
    /// no automatic reconnection uses. Call it once at start, before any session is read.
    /// </summary>
    public async Task CleanUpAsync()
    {
        await _firefoxReader.SweepAsync();
        await _profile.DeleteUnlessKeptAsync();
    }

    /// <summary>Creates the Gemini connection window's owner. Create one for the app.</summary>
    public GeminiConnectionPresenter CreateGeminiConnection(IGeminiConnection connection) =>
        new(Source, Importer, _signIn, _profile, connection, _settings);

    /// <summary>What the Claude sign-in window's connection sheet needs.</summary>
    /// <param name="validateAsync">
    /// Checks an unsaved Cookie header with one real request, and throws when it is refused.
    /// </param>
    public ClaudeSessionImport CreateClaudeImport(Func<string, CancellationToken, Task> validateAsync) =>
        new(Source, Importer, validateAsync);
}

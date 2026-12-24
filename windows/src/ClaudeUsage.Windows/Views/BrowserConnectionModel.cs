using System.ComponentModel;
using System.Runtime.CompilerServices;
using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Views;

/// <summary>Checks a session with one real request and keeps it.</summary>
/// <param name="cookieHeader">Holds only the names the service needs.</param>
/// <param name="accountIndex">Google account number. Always 0 for Claude.</param>
/// <param name="recoverySource">Set only when the user approved automatic reconnection.</param>
/// <param name="cancellationToken">Cancelled when the form closes.</param>
public delegate Task AcceptBrowserSession(
    string cookieHeader,
    int accountIndex,
    GeminiRecoverySource? recoverySource,
    CancellationToken cancellationToken);

/// <summary>
/// State of the connection form, ported from the macOS <c>BrowserConnectionModel</c>. Any change
/// of browser, profile, account or input method takes the consent back. UI thread only.
/// </summary>
public sealed class BrowserConnectionModel : INotifyPropertyChanged
{
    private readonly BrowserSessionProvider _provider;
    private readonly IBrowserSessionSource _source;
    private readonly IBrowserSessionImporter _importer;
    private readonly AcceptBrowserSession _accept;
    private readonly Func<BrowserSessionProvider, string, string?> _checkManualInput;
    private readonly TimeProvider _time;

    private GeminiRecoverySource? _approvedSource;
    private CancellationTokenSource? _operation;
    private object _generation = new();
    private object _discoveryGeneration = new();

    private string _browser;
    private IReadOnlyList<BrowserSessionStore> _stores = [];
    private BrowserSessionStore? _selectedStore;
    private bool _consent;
    private bool _automaticRecoveryConsent;
    private bool _manual;
    private string _secret = string.Empty;
    private int _accountIndex;
    private bool _busy;
    private bool _discovering;
    private LocalizedMessage? _message;

    /// <param name="provider">The service to connect.</param>
    /// <param name="source">Lists profiles and opens the sign-in page.</param>
    /// <param name="importer">Reads the chosen profile after consent.</param>
    /// <param name="accept">Validates and saves the session.</param>
    /// <param name="approvedSource">An earlier approval. Its profile and account are preselected.</param>
    /// <param name="checkManualInput">
    /// Turns typed input into a Cookie header, or null when it is not a usable session.
    /// </param>
    /// <param name="time">The clock that dates a new approval.</param>
    public BrowserConnectionModel(
        BrowserSessionProvider provider,
        IBrowserSessionSource source,
        IBrowserSessionImporter importer,
        AcceptBrowserSession accept,
        GeminiRecoverySource? approvedSource = null,
        Func<BrowserSessionProvider, string, string?>? checkManualInput = null,
        TimeProvider? time = null)
    {
        _provider = provider;
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _importer = importer ?? throw new ArgumentNullException(nameof(importer));
        _accept = accept ?? throw new ArgumentNullException(nameof(accept));
        _checkManualInput = checkManualInput ?? BrowserManualSession.ToCookieHeader;
        _time = time ?? TimeProvider.System;
        Browsers = BrowserSessionScope.For(provider).BrowserIds;
        _browser = Browsers[0];
        if (approvedSource is not null && Browsers.Contains(approvedSource.BrowserId, StringComparer.Ordinal))
        {
            _approvedSource = approvedSource;
            _browser = approvedSource.BrowserId;
            _selectedStore = approvedSource.Store;
            _stores = [approvedSource.Store];
            _accountIndex = approvedSource.AccountIndex;
            _automaticRecoveryConsent = true;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public BrowserSessionProvider Provider => _provider;

    public IReadOnlyList<string> Browsers { get; }

    public string Browser
    {
        get => _browser;
        set
        {
            if (Browsers.Contains(value, StringComparer.Ordinal) && Set(ref _browser, value))
            {
                Stores = [];
                SelectedStore = null;
                SelectionChanged();
                _ = ReloadProfilesAsync();
            }
        }
    }

    public IReadOnlyList<BrowserSessionStore> Stores
    {
        get => _stores;
        private set => Set(ref _stores, value);
    }

    public BrowserSessionStore? SelectedStore
    {
        get => _selectedStore;
        set
        {
            if (Set(ref _selectedStore, value))
            {
                SelectionChanged();
            }
        }
    }

    /// <summary>Permission for this one connection. It is never remembered or preselected.</summary>
    public bool Consent
    {
        get => _consent;
        set => Set(ref _consent, value);
    }

    public bool AutomaticRecoveryConsent
    {
        get => _automaticRecoveryConsent;
        set => Set(ref _automaticRecoveryConsent, value);
    }

    public bool Manual
    {
        get => _manual;
        set
        {
            if (Set(ref _manual, value))
            {
                Secret = string.Empty;
                SelectionChanged();
            }
        }
    }

    public string Secret
    {
        get => _secret;
        set => Set(ref _secret, value ?? string.Empty);
    }

    public int AccountIndex
    {
        get => _accountIndex;
        set
        {
            if (Set(ref _accountIndex, Math.Clamp(value, 0, BrowserSessionScope.MaximumAccountIndex)))
            {
                SelectionChanged();
            }
        }
    }

    public bool Busy
    {
        get => _busy;
        private set => Set(ref _busy, value);
    }

    public bool Discovering
    {
        get => _discovering;
        private set => Set(ref _discovering, value);
    }

    public LocalizedMessage? Message
    {
        get => _message;
        set => Set(ref _message, value);
    }

    public bool CanConnect =>
        Consent && !Busy && (Manual ? Secret.Length > 0 : SelectedStore is not null && !Discovering);

    /// <summary>
    /// Lists the browser's profiles without reading a session. A profile that disappeared is not
    /// replaced by another one.
    /// </summary>
    public async Task ReloadProfilesAsync()
    {
        if (Busy)
        {
            return;
        }

        var generation = new object();
        _discoveryGeneration = generation;
        var browser = Browser;
        Discovering = true;
        IReadOnlyList<BrowserSessionStore> found = [];
        LocalizedMessage? failure = null;
        try
        {
            found = await Task.Run(() => _source.Discover(browser));
        }
        catch (Exception exception)
        {
            failure = BrowserConnectionMessages.For(
                new BrowserSessionException(BrowserSessionError.Unreadable, exception));
        }

        if (!ReferenceEquals(_discoveryGeneration, generation))
        {
            return;
        }

        var previous = SelectedStore;
        Stores = found;
        SelectedStore = previous is null
            ? found.FirstOrDefault()
            : found.FirstOrDefault(store => store.IsSameStoreAs(previous));
        if (previous is null || SelectedStore is null)
        {
            Consent = false;
            AutomaticRecoveryConsent = false;
        }

        Discovering = false;
        Message = failure ?? Message;
    }

    /// <summary>Reads, checks and saves the chosen session. The typed secret is dropped either way.</summary>
    public async Task ConnectAsync()
    {
        if (!CanConnect)
        {
            return;
        }

        var generation = new object();
        _generation = generation;
        var request = new Request(
            SelectedStore, AccountIndex, Consent, AutomaticRecoveryConsent, Manual, Secret);
        using var operation = new CancellationTokenSource();
        _operation = operation;
        Busy = true;
        Message = null;
        try
        {
            var approved = await ConnectCoreAsync(request, operation.Token);
            operation.Token.ThrowIfCancellationRequested();
            _approvedSource = approved;
            Message = new LocalizedMessage("browser_connected");
        }
        catch (Exception exception)
        {
            // Cancelling already reset the form, so only a current failure is shown.
            if (ReferenceEquals(_generation, generation))
            {
                Message = BrowserConnectionMessages.For(exception);
            }
        }
        finally
        {
            if (ReferenceEquals(_generation, generation))
            {
                _operation = null;
                Busy = false;
                Secret = string.Empty;
            }
        }
    }

    /// <summary>Opens the service's sign-in page in the chosen browser. Nothing is read.</summary>
    public void OpenLogin()
    {
        if (Busy)
        {
            return;
        }

        Message = null;
        try
        {
            var store = SelectedStore
                ?? (Browser == BrowserNames.App ? _source.Discover(Browser).FirstOrDefault() : null);
            _source.OpenLogin(store, _provider, AccountIndex);
        }
        catch (BrowserSessionException exception)
        {
            Message = BrowserConnectionMessages.For(exception);
        }
    }

    /// <summary>Stops everything and forgets the secret and both permissions.</summary>
    public void Cancel()
    {
        _generation = new object();
        _discoveryGeneration = new object();
        _operation?.Cancel();
        _operation = null;
        _approvedSource = null;
        Secret = string.Empty;
        Consent = false;
        AutomaticRecoveryConsent = false;
        Discovering = false;
        Busy = false;
    }

    private async Task<GeminiRecoverySource?> ConnectCoreAsync(
        Request request,
        CancellationToken cancellationToken)
    {
        var header = request.Manual
            ? CheckManualInput(request.Secret)
            : await _importer.ReadCookieHeaderAsync(
                request.Store ?? throw new BrowserSessionException(BrowserSessionError.NoSession),
                _provider,
                request.Consent,
                allowInteraction: true,
                cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var recoverySource = RecoverySourceFor(request);
        await _accept(header, request.AccountIndex, recoverySource, cancellationToken);
        return recoverySource;
    }

    private string CheckManualInput(string secret) =>
        _checkManualInput(_provider, secret)
        ?? throw (_provider == BrowserSessionProvider.Claude
            ? new BrowserSessionException(BrowserSessionError.NoSession)
            : new GeminiUsageException(GeminiUsageError.InvalidCookie));

    private GeminiRecoverySource? RecoverySourceFor(Request request)
    {
        if (_provider != BrowserSessionProvider.Gemini
            || request is not { Manual: false, AutomaticRecoveryConsent: true, Store: { } store })
        {
            return null;
        }

        return _approvedSource?.Matches(store, request.AccountIndex) == true
            ? _approvedSource
            : GeminiRecoverySource.Create(
                store, request.AccountIndex, hasConsent: true, _time.GetUtcNow());
    }

    private void SelectionChanged()
    {
        Consent = false;
        AutomaticRecoveryConsent = !Manual
            && _approvedSource?.Matches(SelectedStore, AccountIndex) == true
            && SelectedStore?.BrowserId == Browser;
        Message = null;
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        var couldConnect = CanConnect;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        if (CanConnect != couldConnect)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanConnect)));
        }

        return true;
    }

    private sealed record Request(
        BrowserSessionStore? Store,
        int AccountIndex,
        bool Consent,
        bool AutomaticRecoveryConsent,
        bool Manual,
        string Secret)
    {
        /// <summary>Records print their members, and this one holds a session.</summary>
        public override string ToString() => nameof(Request);
    }
}

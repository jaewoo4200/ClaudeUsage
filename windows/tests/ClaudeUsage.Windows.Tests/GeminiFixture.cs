using ClaudeUsage.Core.Browser;
using ClaudeUsage.Core.Gemini;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>
/// A connected account whose session <c>SID=old</c> has expired, with an approval for automatic
/// reconnection. Nothing here touches a file, a browser or the network.
/// </summary>
internal sealed class GeminiFixture :
    IGeminiSessionStore,
    IGeminiConnectionRecordStore,
    IGeminiUsageClient,
    IBrowserSessionImporter
{
    public const string OldCookie = "SID=old";

    public static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    public static readonly BrowserSessionStore Store = new(
        "firefox",
        @"C:\fixture\Profiles\work",
        "firefox",
        "Firefox Work",
        @"C:\fixture\Profiles\work\cookies.sqlite");

    public GeminiFixture()
    {
        Source = GeminiRecoverySource.Create(Store, 2, hasConsent: true, Start);
        Session = new GeminiWebSession(OldCookie, 2, Source.Id, Source.ScopeFingerprint);
        Fetch = Answer;
    }

    public ManualTimeProvider Time { get; } = new(Start);

    public DateTimeOffset Now => Time.GetUtcNow();

    public GeminiWebSession? Session { get; set; }

    public GeminiUsageError? LoadError { get; set; }

    public bool CanSave { get; set; } = true;

    public bool CanClear { get; set; } = true;

    public bool CanSaveRecords { get; set; } = true;

    public GeminiUsageError? FetchError { get; set; }

    public Func<GeminiWebSession, Task<GeminiUsageFetch>> Fetch { get; set; }

    public Func<CancellationToken, Task<string>> Read { get; set; } = _ => Task.FromResult("SID=fresh");

    public List<GeminiWebSession> Requests { get; } = [];

    public List<BrowserSessionStore> Reads { get; } = [];

    public List<(GeminiWebSession Session, bool AllowInteraction)> Saves { get; } = [];

    /// <summary>The records after each save, whether or not the disk took them.</summary>
    public List<GeminiConnectionRecords> RecordSaves { get; } = [];

    public GeminiConnectionRecords Current { get; private set; } = GeminiConnectionRecords.Empty;

    public GeminiRecoverySource? Source
    {
        get => Current.Source;
        set => Current = Current with { Source = value };
    }

    public GeminiRecoveryAttempt? Attempt => Current.Attempt;

    public GeminiRefreshFailure? Failure => Current.Failure;

    public static GeminiUsageData Usage { get; } = new(new GeminiUsageWindow(24, null), null, "TIER1");

    public static GeminiUsageFetch Result(GeminiWebSession session) => new(Usage, session);

    public GeminiConnectionManager Manager(TimeSpan? readTimeout = null) =>
        new(new GeminiConnectionServices(this, this, this, this), Time, readTimeout);

    public GeminiWebSession? Load() =>
        LoadError is { } error ? throw new GeminiUsageException(error) : Session;

    public bool Save(GeminiWebSession session, bool allowInteraction)
    {
        Saves.Add((session, allowInteraction));
        if (CanSave)
        {
            Session = session;
        }

        return CanSave;
    }

    public bool Clear()
    {
        if (CanClear)
        {
            Session = null;
        }

        return CanClear;
    }

    public bool Save(GeminiConnectionRecords records)
    {
        Current = records;
        RecordSaves.Add(records);
        return CanSaveRecords;
    }

    public Task<GeminiUsageFetch> FetchAsync(GeminiWebSession session, CancellationToken cancellationToken)
    {
        Requests.Add(session);
        return Fetch(session);
    }

    public Task<string> ReadCookieHeaderAsync(
        BrowserSessionStore store,
        BrowserSessionProvider provider,
        bool hasConsent,
        bool allowInteraction,
        CancellationToken cancellationToken)
    {
        Assert.Equal(BrowserSessionProvider.Gemini, provider);
        Assert.True(hasConsent);
        Assert.False(allowInteraction);
        Reads.Add(store);
        return Read(cancellationToken);
    }

    private Task<GeminiUsageFetch> Answer(GeminiWebSession session)
    {
        if (FetchError is { } error)
        {
            throw new GeminiUsageException(error);
        }

        return session.Cookie == OldCookie
            ? throw new GeminiUsageException(GeminiUsageError.AuthExpired)
            : Task.FromResult(Result(session));
    }
}

/// <summary>A read or request that waits until the test lets it go on.</summary>
internal sealed class GeminiGate
{
    private readonly TaskCompletionSource _started = new();
    private readonly TaskCompletionSource _released = new();

    public Task Started => _started.Task.WaitAsync(TimeSpan.FromSeconds(5));

    public void Release() => _released.TrySetResult();

    public async Task<T> HoldAsync<T>(T result)
    {
        _started.TrySetResult();
        await _released.Task;
        return result;
    }
}

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Core.Gemini;

/// <summary>
/// The user's written consent to read one browser store again after the session expires. It
/// covers exactly one store and one account number, never a whole browser.
/// </summary>
public sealed record GeminiRecoverySource(
    Guid Id,
    int ConsentVersion,
    DateTimeOffset ApprovedAt,
    [property: JsonPropertyName("browserID")] string BrowserId,
    [property: JsonPropertyName("profileID")] string ProfileId,
    string StoreKind,
    string DatabasePath,
    string Label,
    int AccountIndex,
    DateTimeOffset? LastAttemptAt = null)
{
    public const int CurrentConsentVersion = 1;
    public const int MaximumAccountIndex = 9;

    /// <summary>The app's own sign-in window. Its store has to be opened, not only read.</summary>
    public const string SignInWindowStoreKind = "webview2";

    private static readonly Dictionary<string, string> StoreKindOfBrowser = new(StringComparer.Ordinal)
    {
        ["claudeusage"] = SignInWindowStoreKind,
        ["firefox"] = "firefox",
    };

    // The fingerprint is stored with the session, so the escaping must never change.
    private static readonly JsonSerializerOptions FingerprintOptions = new(JsonSerializerOptions.Default);

    /// <exception cref="BrowserSessionException">There is no consent, or the store is not concrete.</exception>
    public static GeminiRecoverySource Create(
        BrowserSessionStore store,
        int accountIndex,
        bool hasConsent,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(store);
        if (!hasConsent)
        {
            throw new BrowserSessionException(BrowserSessionError.ConsentRequired);
        }

        var source = new GeminiRecoverySource(
            Guid.NewGuid(),
            CurrentConsentVersion,
            now.ToUniversalTime(),
            store.BrowserId,
            store.ProfileId,
            store.StoreKind,
            NormalizeLocalPath(store.DatabasePath) ?? string.Empty,
            store.Label,
            accountIndex);
        return source.IsValid
            ? source
            : throw new BrowserSessionException(BrowserSessionError.BrowserUnavailable);
    }

    [JsonIgnore]
    public BrowserSessionStore Store => new(BrowserId, ProfileId, StoreKind, Label, DatabasePath);

    /// <summary>False for a record this version cannot honour. It then counts as no consent.</summary>
    [JsonIgnore]
    public bool IsValid =>
        ConsentVersion == CurrentConsentVersion
        && AccountIndex is >= 0 and <= MaximumAccountIndex
        && !string.IsNullOrEmpty(ProfileId)
        && StoreKindOfBrowser.TryGetValue(BrowserId, out var storeKind)
        && storeKind == StoreKind
        && NormalizeLocalPath(DatabasePath) is not null;

    /// <summary>
    /// Identifies what was approved. A copy is kept inside the encrypted session, so changing the
    /// readable record cannot point an approved read at another store.
    /// </summary>
    [JsonIgnore]
    public string ScopeFingerprint
    {
        get
        {
            string[] scope =
            [
                Id.ToString("D").ToUpperInvariant(),
                ConsentVersion.ToString(CultureInfo.InvariantCulture),
                BrowserId,
                ProfileId,
                StoreKind,
                DatabasePath,
                AccountIndex.ToString(CultureInfo.InvariantCulture),
            ];
            return Convert.ToHexStringLower(
                SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(scope, FingerprintOptions)));
        }
    }

    /// <summary>The label may change without the approval becoming another one.</summary>
    public bool Matches(BrowserSessionStore? store, int accountIndex) =>
        store is not null
        && IsValid
        && AccountIndex == accountIndex
        && string.Equals(BrowserId, store.BrowserId, StringComparison.Ordinal)
        && string.Equals(ProfileId, store.ProfileId, StringComparison.Ordinal)
        && string.Equals(StoreKind, store.StoreKind, StringComparison.Ordinal)
        && string.Equals(
            NormalizeLocalPath(DatabasePath),
            NormalizeLocalPath(store.DatabasePath),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>Null for anything but an absolute path on this PC, such as a network share.</summary>
    private static string? NormalizeLocalPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return null;
        }

        try
        {
            var fullPath = Path.GetFullPath(path);
            return fullPath.StartsWith(@"\\", StringComparison.Ordinal) ? null : fullPath;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            return null;
        }
    }
}

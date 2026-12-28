namespace ClaudeUsage.Core.Browser;

public static class BrowserSessionStoreIdentity
{
    /// <summary>The label may change without the store becoming another one.</summary>
    public static bool IsSameStoreAs(this BrowserSessionStore? store, BrowserSessionStore? other) =>
        ReferenceEquals(store, other)
        || (store is not null
            && other is not null
            && string.Equals(store.BrowserId, other.BrowserId, StringComparison.Ordinal)
            && string.Equals(store.ProfileId, other.ProfileId, StringComparison.Ordinal)
            && string.Equals(store.StoreKind, other.StoreKind, StringComparison.Ordinal)
            && string.Equals(store.DatabasePath, other.DatabasePath, StringComparison.OrdinalIgnoreCase));
}

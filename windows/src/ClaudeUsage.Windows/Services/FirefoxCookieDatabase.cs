using System.Runtime.InteropServices;
using ClaudeUsage.Core.Browser;

namespace ClaudeUsage.Windows.Services;

/// <summary>SQLite could not answer. The code is safe to log; no path or value is kept.</summary>
internal sealed class FirefoxCookieDatabaseException(int resultCode)
    : Exception($"Firefox cookie database failed with SQLite result {resultCode}.")
{
    public int ResultCode { get; } = resultCode;
}

/// <summary>
/// Reads named cookies from a private copy of Firefox's <c>cookies.sqlite</c> with the SQLite
/// library that Windows ships.
/// </summary>
internal static partial class FirefoxCookieDatabase
{
    private const string Library = "winsqlite3.dll";
    private const int Ok = 0;
    private const int Row = 100;
    private const int Done = 101;
    private const int OpenReadWrite = 0x2;
    private const int OpenPrivateCache = 0x40000;

    // Newer versions store milliseconds. As seconds, this number is the year 5138.
    private const long MillisecondThreshold = 100_000_000_000;

    private static readonly nint CopyText = -1;

    /// <param name="path">A private copy. SQLite merges its write-ahead log on opening.</param>
    /// <remarks>
    /// Cookies of containers and of partitioned sites have origin attributes. They can belong to
    /// another account, so only the default context is read.
    /// </remarks>
    /// <exception cref="FirefoxCookieDatabaseException">The file is damaged or has another layout.</exception>
    internal static IReadOnlyList<BrowserCookieRecord> Read(string path, BrowserSessionScope scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(scope);
        string[] hosts = [.. scope.CookieDomains.SelectMany(domain => new[] { domain, "." + domain })];
        string[] names = [.. scope.CookieNames];
        var sql = "SELECT host, name, path, value, expiry, isSecure FROM moz_cookies "
            + $"WHERE originAttributes = '' AND host IN ({Placeholders(hosts)}) AND name IN ({Placeholders(names)})";

        // The library asks for UTF-8 paths, whatever the system code page is.
        var opened = sqlite3_open_v2(path, out var database, OpenReadWrite | OpenPrivateCache, 0);
        try
        {
            Check(opened);
            return Query(database, sql, [.. hosts, .. names]);
        }
        finally
        {
            _ = sqlite3_close_v2(database);
        }
    }

    private static List<BrowserCookieRecord> Query(nint database, string sql, string[] parameters)
    {
        var statement = nint.Zero;
        try
        {
            Check(sqlite3_prepare_v2(database, sql, -1, out statement, out _));
            for (var index = 0; index < parameters.Length; index++)
            {
                Check(sqlite3_bind_text(statement, index + 1, parameters[index], -1, CopyText));
            }

            var records = new List<BrowserCookieRecord>();
            int result;
            while ((result = sqlite3_step(statement)) == Row)
            {
                records.Add(ReadRow(statement));
            }

            return result == Done ? records : throw new FirefoxCookieDatabaseException(result);
        }
        finally
        {
            _ = sqlite3_finalize(statement);
        }
    }

    private static BrowserCookieRecord ReadRow(nint statement)
    {
        var host = Text(statement, 0);
        return new BrowserCookieRecord(
            host,
            Text(statement, 1),
            Text(statement, 2),
            Text(statement, 3),
            ExpiryOf(sqlite3_column_int64(statement, 4)),
            IsSecure: sqlite3_column_int64(statement, 5) != 0,
            IsHostOnly: !host.StartsWith('.'));
    }

    private static DateTimeOffset ExpiryOf(long value)
    {
        var milliseconds = value > MillisecondThreshold ? value : Math.Max(value, 0) * 1000;
        return DateTimeOffset.FromUnixTimeMilliseconds(
            Math.Min(milliseconds, DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()));
    }

    private static string Text(nint statement, int column) =>
        Marshal.PtrToStringUTF8(sqlite3_column_text(statement, column)) ?? string.Empty;

    private static string Placeholders(string[] values) =>
        string.Join(",", Enumerable.Repeat("?", values.Length));

    private static void Check(int result)
    {
        if (result != Ok)
        {
            throw new FirefoxCookieDatabaseException(result);
        }
    }

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int sqlite3_open_v2(string filename, out nint database, int flags, nint vfs);

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int sqlite3_close_v2(nint database);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int sqlite3_prepare_v2(
        nint database, string sql, int byteCount, out nint statement, out nint tail);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int sqlite3_bind_text(
        nint statement, int index, string value, int byteCount, nint destructor);

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int sqlite3_step(nint statement);

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint sqlite3_column_text(nint statement, int column);

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial long sqlite3_column_int64(nint statement, int column);

    [LibraryImport(Library)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int sqlite3_finalize(nint statement);
}

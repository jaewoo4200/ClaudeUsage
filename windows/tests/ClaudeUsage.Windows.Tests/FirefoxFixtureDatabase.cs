using System.Runtime.InteropServices;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Writes a cookie file with Firefox's layout and invented rows.</summary>
internal sealed class FirefoxFixtureDatabase : IDisposable
{
    private const int CreateReadWrite = 0x2 | 0x4;
    private nint _handle;
    private int _nextId = 1;

    public FirefoxFixtureDatabase(string path, bool writeAheadLog = false)
    {
        Assert.Equal(0, sqlite3_open_v2(path, out _handle, CreateReadWrite, 0));
        if (writeAheadLog)
        {
            Execute("PRAGMA journal_mode=WAL; PRAGMA wal_autocheckpoint=0;");
        }

        Execute("""
            CREATE TABLE moz_cookies (
                id INTEGER PRIMARY KEY, originAttributes TEXT NOT NULL DEFAULT '', name TEXT, value TEXT,
                host TEXT, path TEXT, expiry INTEGER, lastAccessed INTEGER, creationTime INTEGER,
                isSecure INTEGER, isHttpOnly INTEGER, inBrowserElement INTEGER DEFAULT 0,
                sameSite INTEGER DEFAULT 0, schemeMap INTEGER DEFAULT 0,
                CONSTRAINT moz_uniqueid UNIQUE (name, host, path, originAttributes));
            """);
    }

    /// <summary>Moves everything written so far from the log into the main file.</summary>
    public void Checkpoint() => Execute("PRAGMA wal_checkpoint(TRUNCATE);");

    public void Insert(
        string host,
        string name,
        string value,
        long expiry = 4_102_444_800,
        string originAttributes = "",
        string path = "/",
        bool isSecure = true) =>
        Execute(
            "INSERT INTO moz_cookies "
            + "(id, originAttributes, name, value, host, path, expiry, lastAccessed, creationTime, isSecure, isHttpOnly) "
            + $"VALUES ({_nextId++}, '{originAttributes}', '{name}', '{value}', '{host}', '{path}', {expiry}, 1, 1, "
            + $"{(isSecure ? 1 : 0)}, 1);");

    public void Dispose()
    {
        if (_handle != 0)
        {
            _ = sqlite3_close_v2(_handle);
            _handle = 0;
        }
    }

    private void Execute(string sql) => Assert.Equal(0, sqlite3_exec(_handle, sql, 0, 0, 0));

    [DllImport("winsqlite3.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_open_v2(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string filename, out nint database, int flags, nint vfs);

    [DllImport("winsqlite3.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_exec(
        nint database, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql, nint callback, nint context, nint message);

    [DllImport("winsqlite3.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int sqlite3_close_v2(nint database);
}

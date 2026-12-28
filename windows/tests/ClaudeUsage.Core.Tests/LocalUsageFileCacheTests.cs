using ClaudeUsage.Core.History;

namespace ClaudeUsage.Core.Tests;

/// <summary>The loader returns 1, 2, 3 and so on, so a repeated number means the cache answered.</summary>
public sealed class LocalUsageFileCacheTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Day = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);

    private readonly TemporaryLogFolder _folder = new();
    private int _reads;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void UnchangedFilesAreReusedAndRewritesReplacementsAndNewDaysAreNot()
    {
        var file = _folder.Write("usage.jsonl", "one"u8.ToArray());
        var modified = File.GetLastWriteTimeUtc(file);
        var cache = new LocalUsageFileCache<int>();
        Assert.Equal(1, Read(cache, file));
        Assert.Equal(1, Read(cache, file, Now.AddSeconds(300)));

        // Same size and restored write time: only the change time tells the difference.
        WaitForTheNextFileTime();
        File.WriteAllBytes(file, "two"u8.ToArray());
        File.SetLastWriteTimeUtc(file, modified);
        Assert.Equal(2, Read(cache, file));

        var replacement = _folder.Write("replacement.tmp", "tri"u8.ToArray());
        File.Move(replacement, file, overwrite: true);
        File.SetLastWriteTimeUtc(file, modified);
        Assert.Equal(3, Read(cache, file));

        File.WriteAllBytes(file, "longer"u8.ToArray());
        Assert.Equal(4, Read(cache, file));
        File.WriteAllBytes(file, []);
        Assert.Equal(5, Read(cache, file));
        Assert.Equal(6, Read(cache, file, Day.AddDays(1), Day.AddDays(1)));

        File.Delete(file);
        Assert.Equal(7, Read(cache, file));
        Assert.Equal(8, Read(cache, file));
    }

    [Fact]
    public void ReadingAFileDoesNotInvalidateIt()
    {
        var file = _folder.Write("usage.jsonl", ["one", "two"]);
        var cache = new LocalUsageFileCache<int>();
        Assert.Equal(1, Read(cache, file));

        LocalUsageLogReader.ForEachLine(file, _ => { });

        Assert.Equal(1, Read(cache, file));
    }

    [Fact]
    public void IncompleteOversizeAndExpiredResultsAreReadAgain()
    {
        var file = _folder.Write("usage.jsonl", "data"u8.ToArray());
        var cache = new LocalUsageFileCache<int>(byteLimit: 200, fileLimit: 1);
        int ReadAt(DateTimeOffset now, bool isComplete = true, long bytes = 100) => cache.Read(
            file,
            Day,
            now,
            () => new LocalUsageParsedFile<int>(++_reads, bytes, isComplete, Now.AddSeconds(60)));

        Assert.Equal(1, ReadAt(Now, isComplete: false));
        Assert.Equal(2, ReadAt(Now, bytes: 300));
        Assert.Equal(3, ReadAt(Now));
        Assert.Equal(3, ReadAt(Now.AddSeconds(30)));
        Assert.Equal(4, ReadAt(Now.AddSeconds(60)));

        // The clock was set back behind the cached scan.
        Assert.Equal(5, ReadAt(Now.AddSeconds(-1)));

        var other = _folder.Write("other.jsonl", "data"u8.ToArray());
        cache.Read(other, Day, Now, () => new LocalUsageParsedFile<int>(10, 100));
        Assert.Equal(6, ReadAt(Now));
    }

    [Fact]
    public void TheLeastRecentlyUsedFileLeavesFirst()
    {
        var files = new[] { "a", "b", "c" }
            .Select(name => _folder.Write($"{name}.jsonl", [name]))
            .ToArray();
        var cache = new LocalUsageFileCache<int>(byteLimit: 250);
        Assert.Equal(1, Read(cache, files[0]));
        Assert.Equal(2, Read(cache, files[1]));
        Assert.Equal(1, Read(cache, files[0]));

        Assert.Equal(3, Read(cache, files[2]));

        Assert.Equal(1, Read(cache, files[0]));
        Assert.Equal(4, Read(cache, files[1]));
    }

    [Fact]
    public void AFileThatGrowsWhileItIsReadIsNotRemembered()
    {
        var file = _folder.Write("usage.jsonl", ["one"]);
        var cache = new LocalUsageFileCache<int>();

        var first = cache.Read(file, Day, Now, () =>
        {
            File.AppendAllText(file, "two\n");
            return new LocalUsageParsedFile<int>(++_reads, 100);
        });

        Assert.Equal(1, first);
        Assert.Equal(2, Read(cache, file));
        Assert.Equal(2, Read(cache, file));
    }

    [Fact]
    public void AFileThatIsAppendedThroughAnOpenHandleIsReadAgain()
    {
        var file = _folder.Write("usage.jsonl", ["one"]);
        using var writer = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        var cache = new LocalUsageFileCache<int>();
        Assert.Equal(1, Read(cache, file));
        Assert.Equal(1, Read(cache, file));

        writer.Write("two\n"u8);
        writer.Flush();

        Assert.Equal(2, Read(cache, file));
    }

    [Fact]
    public void ASignatureNeedsAnExistingFile()
    {
        Assert.Null(LocalFileSignature.TryRead(_folder.PathOf("missing.jsonl")));
        Assert.Null(LocalFileSignature.TryRead(_folder.Root));
        Assert.Equal(4, LocalFileSignature.TryRead(_folder.Write("a.jsonl", ["one"]))?.Size);
    }

    // Windows stamps files with the system tick, so two changes within it look simultaneous.
    private static void WaitForTheNextFileTime() => Thread.Sleep(40);

    private int Read(
        LocalUsageFileCache<int> cache,
        string file,
        DateTimeOffset? now = null,
        DateTimeOffset? day = null) =>
        cache.Read(file, day ?? Day, now ?? Now, () => new LocalUsageParsedFile<int>(++_reads, 100));
}

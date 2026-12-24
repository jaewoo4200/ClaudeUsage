using System.Diagnostics;
using ClaudeUsage.Core.History;

namespace ClaudeUsage.Core.Tests;

public sealed class LocalUsageLogFilesTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 11, 24, 0, 0, 0, TimeSpan.Zero);

    private readonly TemporaryLogFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void FilesWrittenSinceTheStartOfTheDayAreFoundWithoutAnUpperBound()
    {
        Write("before.jsonl", Start.AddSeconds(-1));
        Write("start.jsonl", Start);
        Write("nested/deep/later.JSONL", Start.AddHours(3));
        Write("tomorrow.jsonl", Start.AddDays(2));
        Write("notes.txt", Start.AddHours(3));
        Write("archive.jsonl.bak", Start.AddHours(3));

        Assert.Equal(["later.JSONL", "start.jsonl", "tomorrow.jsonl"], Find(_folder.Root));
    }

    [Fact]
    public void HiddenFilesAndFoldersAreSkippedButTheRootMayStartWithADot()
    {
        Write(".tool/projects/seen.jsonl", Start);
        Write(".tool/projects/.dot.jsonl", Start);
        Write(".tool/projects/.dotfolder/inside.jsonl", Start);
        File.SetAttributes(Write(".tool/projects/hidden.jsonl", Start), FileAttributes.Hidden);

        Assert.Equal(["seen.jsonl"], Find(_folder.PathOf(".tool")));
    }

    [Fact]
    public void LinkedFoldersAreNotFollowed()
    {
        Write("outside/linked.jsonl", Start);
        Write("root/own.jsonl", Start);
        CreateJunction(_folder.PathOf("root/link"), _folder.PathOf("outside"));
        Assert.True(File.Exists(_folder.PathOf("root/link/linked.jsonl")));

        Assert.Equal(["own.jsonl"], Find(_folder.PathOf("root")));
    }

    [Fact]
    public void AMissingFolderGivesAnIncompleteEmptyListing()
    {
        var listing = LocalUsageLogFiles.ModifiedSince(_folder.PathOf("missing"), Start);

        Assert.Empty(listing.Paths);
        Assert.False(listing.IsComplete);
    }

    [Fact]
    public void ALogThatStaysOpenSinceYesterdayIsFoundOnceItIsWrittenToday()
    {
        var path = Write("open.jsonl", DateTimeOffset.UtcNow.AddDays(-3));
        var today = DateTimeOffset.UtcNow.AddHours(-1);
        Assert.Empty(LocalUsageLogFiles.ModifiedSince(_folder.Root, today).Paths);

        using var writer = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        writer.Write("more\n"u8);
        writer.Flush();

        Assert.Equal([path], LocalUsageLogFiles.ModifiedSince(_folder.Root, today).Paths);
    }

    [Fact]
    public void TodayStartsAtLocalMidnight()
    {
        var seoul = TimeZoneInfo.CreateCustomTimeZone("Test/Seoul", TimeSpan.FromHours(9), "Seoul", "Seoul");
        var now = new DateTimeOffset(2026, 11, 23, 15, 5, 0, TimeSpan.Zero);

        Assert.Equal(
            new DateTimeOffset(2026, 11, 24, 0, 0, 0, TimeSpan.FromHours(9)),
            LocalUsageScanWindow.ForToday(now, seoul).Start);
        Assert.Equal(
            new DateTimeOffset(2026, 11, 23, 0, 0, 0, TimeSpan.Zero),
            LocalUsageScanWindow.ForToday(now, TimeZoneInfo.Utc).Start);
    }

    [Fact]
    public void TodayStartsAtTheClockChangeWhenMidnightIsSkipped()
    {
        // Clocks jump from 00:00 to 01:00 on 5 April in this zone.
        var zone = ZoneWithClockChangeAtMidnight();
        var now = new DateTimeOffset(2026, 4, 5, 12, 0, 0, TimeSpan.FromHours(-3));

        Assert.Equal(
            new DateTimeOffset(2026, 4, 5, 4, 0, 0, TimeSpan.Zero),
            LocalUsageScanWindow.ForToday(now, zone).Start.ToUniversalTime());
    }

    [Fact]
    public void TodayStartsAtTheFirstMidnightWhenItHappensTwice()
    {
        // Clocks go back from 01:00 to 00:00 on 4 October in this zone.
        var zone = ZoneWithClockChangeAtMidnight();
        var now = new DateTimeOffset(2026, 10, 4, 12, 0, 0, TimeSpan.FromHours(-4));

        Assert.Equal(
            new DateTimeOffset(2026, 10, 4, 3, 0, 0, TimeSpan.Zero),
            LocalUsageScanWindow.ForToday(now, zone).Start.ToUniversalTime());
    }

    [Fact]
    public void LogFoldersFollowTheToolsOwnVariables()
    {
        var home = _folder.PathOf("home");
        string? Moved(string name) => name switch
        {
            "CLAUDE_CONFIG_DIR" => _folder.PathOf("claude-profile"),
            "CODEX_HOME" => _folder.PathOf("codex-profile"),
            _ => null,
        };

        Assert.Equal(
            _folder.PathOf(Path.Combine("claude-profile", "projects")),
            LocalUsagePaths.ClaudeProjects(Moved, home));
        Assert.Equal(_folder.PathOf("codex-profile"), LocalUsagePaths.CodexHome(Moved, home));
        foreach (var unset in new string?[] { null, string.Empty, " " })
        {
            Assert.Equal(Path.Combine(home, ".claude", "projects"), LocalUsagePaths.ClaudeProjects(_ => unset, home));
            Assert.Equal(Path.Combine(home, ".codex"), LocalUsagePaths.CodexHome(_ => unset, home));
        }
    }

    private static TimeZoneInfo ZoneWithClockChangeAtMidnight()
    {
        var rule = TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
            new DateTime(2000, 1, 1),
            new DateTime(2099, 12, 31),
            TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 0, 0, 0), 4, 5),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 1, 0, 0), 10, 4));
        return TimeZoneInfo.CreateCustomTimeZone(
            "Test/Midnight",
            TimeSpan.FromHours(-4),
            "Test",
            "Test",
            "Test summer",
            [rule]);
    }

    // Unlike a symbolic link, a junction needs no administrator rights.
    private static void CreateJunction(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe")
        {
            ArgumentList = { "/c", "mklink", "/J", link.Replace('/', '\\'), target.Replace('/', '\\') },
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        });
        Assert.NotNull(process);
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private static string[] Find(string root) =>
        [.. LocalUsageLogFiles.ModifiedSince(root, Start).Paths
            .Select(path => Path.GetFileName(path)!)
            .Order(StringComparer.Ordinal)];

    private string Write(string relativePath, DateTimeOffset writtenAt)
    {
        var path = Path.GetFullPath(_folder.Write(relativePath, ["{}"]));
        File.SetLastWriteTimeUtc(path, writtenAt.UtcDateTime);
        return path;
    }
}

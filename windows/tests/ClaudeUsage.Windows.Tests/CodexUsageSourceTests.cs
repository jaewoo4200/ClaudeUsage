using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

/// <summary>Drives the client and the source against small PowerShell scripts, never real Codex.</summary>
public sealed class CodexUsageSourceTests : IDisposable
{
    private const string Greeting = """0 {"id":0,"result":{}}""";
    private const string Limits = """0 {"id":7,"result":{"rateLimits":{"primary":{"usedPercent":12}}}}""";
    private const string Tokens =
        """{"id":8,"result":{"dailyUsageBuckets":[{"startDate":"2026-09-17","tokens":34}]}}""";

    /// <summary>
    /// Prints one line per reply after its delay in milliseconds. It waits for the usage requests
    /// after it answered the greeting.
    /// </summary>
    private const string ServerScript = """
        param([Parameter(Mandatory = $true)][string]$RepliesPath)
        $ErrorActionPreference = "Stop"
        [void][Console]::In.ReadLine()
        foreach ($reply in [IO.File]::ReadAllLines($RepliesPath)) {
            if ($reply -eq "exit") { exit 1 }
            $delay, $text = $reply -split " ", 2
            Start-Sleep -Milliseconds ([int]$delay)
            [Console]::Out.WriteLine($text)
            [Console]::Out.Flush()
            if ($text.StartsWith('{"id":0,')) {
                1..3 | ForEach-Object { [void][Console]::In.ReadLine() }
            }
        }
        Start-Sleep -Seconds 60
        """;

    private static readonly TimeSpan Generous = TimeSpan.FromSeconds(30);

    private readonly string _root =
        Path.Combine(Path.GetTempPath(), $"claudeusage-codex-source-{Guid.NewGuid():N}");

    private readonly List<string> _started = [];
    private readonly AppSettings _settings = new();

    public CodexUsageSourceTests()
    {
        Directory.CreateDirectory(_root);
        File.WriteAllText(Path.Combine(_root, "server.ps1"), ServerScript, new UTF8Encoding(false));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task SlowTokenUsageIsStillReported()
    {
        AddCodex("slow", Greeting, Limits, "3000 " + Tokens);

        var usage = await Source(Generous).FetchAsync();

        Assert.Equal(12, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Equal(34, usage.TokenActivity?.TokensOn(new DateOnly(2026, 9, 17)));
    }

    [Fact]
    public async Task MissingTokenUsageKeepsTheLimitsAfterTheTotalTime()
    {
        AddCodex("silent", Greeting, Limits);

        var usage = await FetchWithTimeForTheLimits();

        Assert.Equal(12, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Null(usage.TokenActivity);

        // A busy PC may need longer than the first limit until PowerShell has sent the limits.
        async Task<OpenAIUsageData> FetchWithTimeForTheLimits()
        {
            try
            {
                return await Source(TimeSpan.FromSeconds(6)).FetchAsync();
            }
            catch (CodexRpcException exception) when (exception.Kind == CodexRpcErrorKind.Timeout)
            {
                return await Source(Generous).FetchAsync();
            }
        }
    }

    [Theory]
    [InlineData("""{"id":7,"result":null}""", CodexRpcErrorKind.Protocol)]
    [InlineData("""{"id":7}""", CodexRpcErrorKind.Protocol)]
    [InlineData("""{"id":7,"result":[1]}""", CodexRpcErrorKind.Protocol)]
    [InlineData("""{"id":7,"error":"text"}""", CodexRpcErrorKind.Protocol)]
    [InlineData("""{"id":7,"error":{"message":5}}""", CodexRpcErrorKind.Protocol)]
    [InlineData("""{"id":7,"error":{"message":"login required"}}""", CodexRpcErrorKind.AuthenticationRequired)]
    [InlineData("""{"id":7,"error":{"message":"Unauthorized"}}""", CodexRpcErrorKind.AuthenticationRequired)]
    [InlineData("""{"id":7,"error":{"message":"server busy"}}""", CodexRpcErrorKind.Rejected)]
    public async Task ABadAnswerFailsAtOnceAndNoOtherCopyIsTried(string reply, CodexRpcErrorKind expected)
    {
        AddCodex("bad", Greeting, "0 " + reply);
        AddCodex("other", Greeting, Limits, "0 " + Tokens);
        var clock = Stopwatch.StartNew();

        var exception = await Assert.ThrowsAsync<CodexRpcException>(() => Source(Generous).FetchAsync());

        Assert.Equal(expected, exception.Kind);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"It took {clock.Elapsed}.");
        Assert.Equal(["bad"], _started);
    }

    [Fact]
    public async Task ServerErrorsKeepTheirOwnExplanation()
    {
        AddCodex("busy", Greeting, """0 {"id":7,"error":{"message":"server busy"}}""");

        var exception = await Assert.ThrowsAsync<CodexRpcException>(() => Source(Generous).FetchAsync());

        Assert.Equal("server busy", exception.Message);
    }

    [Fact]
    public async Task AnUnknownShapeOfTheLimitsIsAJsonError()
    {
        AddCodex("changed", Greeting, """0 {"id":7,"result":{}}""", "0 " + Tokens);

        await Assert.ThrowsAsync<JsonException>(() => Source(Generous).FetchAsync());
    }

    [Fact]
    public async Task ErrorsBeforeTheLimitsAndOtherOutputAreIgnored()
    {
        AddCodex(
            "chatty",
            "0 starting up",
            "0 [1,2]",
            """0 {"id":"seven","result":{}}""",
            """0 {"method":"notice","params":{}}""",
            """0 {"id":0,"error":{"message":"unknown client"}}""",
            Limits,
            """0 {"id":8,"error":{"message":"not supported"}}""");

        var usage = await Source(Generous).FetchAsync();

        Assert.Equal(12, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Null(usage.TokenActivity);
    }

    [Fact]
    public async Task TheNextCopyIsTriedWhenOneCannotRun()
    {
        AddCodex("missing");
        AddCodex("ends", "exit");
        AddCodex("works", Greeting, Limits, "0 " + Tokens);

        var usage = await Source(Generous).FetchAsync();

        Assert.Equal(12, usage.RateLimit?.PrimaryWindow?.UsedPercent);
        Assert.Equal(["missing", "ends", "works"], _started);
    }

    [Fact]
    public async Task ATimeoutDoesNotStartAnotherCopy()
    {
        AddCodex("stuck", Greeting);
        AddCodex("works", Greeting, Limits, "0 " + Tokens);

        var exception = await Assert.ThrowsAsync<CodexRpcException>(
            () => Source(TimeSpan.FromSeconds(4)).FetchAsync());

        Assert.Equal(CodexRpcErrorKind.Timeout, exception.Kind);
        Assert.Equal("Codex app-server timed out", exception.Message);
        Assert.Equal(["stuck"], _started);
    }

    [Fact]
    public async Task WithoutAWorkingCopyTheMostTellingErrorIsReported()
    {
        AddCodex("missing");
        var missing = await Assert.ThrowsAsync<CodexRpcException>(() => Source(Generous).FetchAsync());

        AddCodex("ends", "exit");
        var ended = await Assert.ThrowsAsync<CodexRpcException>(() => Source(Generous).FetchAsync());

        Assert.Equal(CodexRpcErrorKind.Unavailable, missing.Kind);
        Assert.Equal(CodexRpcErrorKind.ProcessExited, ended.Kind);
    }

    [Fact]
    public async Task AnInstallationOrRemovalIsNoticedByTheSameSource()
    {
        var source = Source(Generous);
        Assert.False(source.IsAvailable);
        var exception = await Assert.ThrowsAsync<CodexRpcException>(() => source.FetchAsync());
        Assert.Equal(CodexRpcErrorKind.Unavailable, exception.Kind);
        Assert.Empty(_started);

        AddCodex("works", Greeting, Limits, "0 " + Tokens);
        Assert.True(source.IsAvailable);
        Assert.Empty(_started);
        Assert.NotNull(await source.FetchAsync());

        Directory.Delete(Path.Combine(_root, "bin"), recursive: true);
        Assert.False(source.IsAvailable);
        await Assert.ThrowsAsync<CodexRpcException>(() => source.FetchAsync());
    }

    [Fact]
    public async Task CancellingIsNotReportedAsAFailure()
    {
        AddCodex("stuck", Greeting);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Source(Generous).FetchAsync(cancellation.Token));
    }

    /// <summary>
    /// Asks the installed Codex for the usage of the signed-in account, like the macOS live test.
    /// </summary>
    [OptInFact("CLAUDEUSAGE_LIVE_CODEX_TEST")]
    public async Task TheInstalledCodexAnswersWhenAskedFor()
    {
        var source = new CodexUsageSource(new CodexExecutableLocator(_settings), new CodexAppServerClient());

        var usage = await source.FetchAsync();

        Assert.NotEmpty(usage.Counters);
        Assert.All(usage.Counters, counter => Assert.InRange(counter.Window.UsedPercent, 0, double.MaxValue));
    }

    private CodexUsageSource Source(TimeSpan totalTimeout) => new(
        new CodexExecutableLocator(_settings, Locations),
        new CodexAppServerClient(null, CreateStartInfo, totalTimeout, optionalTokenGrace: totalTimeout));

    /// <summary>Copies are tried in the order they were added.</summary>
    private void AddCodex(string name, params string[] replies)
    {
        var bin = Path.Combine(_root, "bin");
        var order = Directory.Exists(bin) ? Directory.GetDirectories(bin).Length : 0;
        var folder = Path.Combine(bin, name);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "codex.exe"), "not a program");
        File.WriteAllLines(Path.Combine(folder, "replies.txt"), replies, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(folder, "order.txt"), $"{order}");
    }

    private CodexSearchLocations Locations()
    {
        var bin = Path.Combine(_root, "bin");
        var folders = Directory.Exists(bin)
            ? Directory.GetDirectories(bin).OrderBy(folder =>
                int.Parse(File.ReadAllText(Path.Combine(folder, "order.txt")), null))
            : Enumerable.Empty<string>();
        var nowhere = Path.Combine(_root, "nowhere");
        return new CodexSearchLocations(
            nowhere,
            nowhere,
            nowhere,
            nowhere,
            string.Join(Path.PathSeparator, folders),
            IsArm64: false,
            static () => null);
    }

    private ProcessStartInfo CreateStartInfo(string executablePath)
    {
        var folder = Path.GetDirectoryName(executablePath)!;
        _started.Add(Path.GetFileName(folder));
        var startInfo = CodexAppServerClient.CreateStartInfo(executablePath);
        var replies = Path.Combine(folder, "replies.txt");
        if (new FileInfo(replies).Length == 0)
        {
            // The placeholder is no program, so Windows refuses to start it.
            return startInfo;
        }

        startInfo.FileName = Path.Combine(
            Environment.SystemDirectory,
            "WindowsPowerShell",
            "v1.0",
            "powershell.exe");
        startInfo.ArgumentList.Clear();
        foreach (var argument in (string[])
                 [
                     "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass",
                     "-File", Path.Combine(_root, "server.ps1"), replies,
                 ])
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }
}

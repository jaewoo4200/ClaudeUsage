using System.IO;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class ClaudeLoginCaptureTests
{
    private const string HomePage = "https://claude.ai/new";

    private static readonly IReadOnlyList<ClaudeLoginCookieCandidate> SignedIn =
    [
        new("sessionKey", "fixture-session", ".claude.ai", "/"),
        new("lastActiveOrg", "0f1e2d3c", ".claude.ai", "/"),
        new("analytics", "drop", ".claude.ai", "/"),
    ];

    private readonly MemoryClaudeCookieStore _store = new();
    private int _reads;

    [Fact]
    public async Task ASessionIsSavedOnceWithTheOrganizationAndNothingElse()
    {
        using var capture = Running();

        Assert.Equal(ClaudeLoginCaptureResult.Saved, await TakeAsync(capture, HomePage));
        Assert.Equal(ClaudeLoginCaptureResult.Nothing, await TakeAsync(capture, HomePage));

        Assert.Equal("sessionKey=fixture-session; lastActiveOrg=0f1e2d3c", _store.Saved);
        Assert.Equal((1, 1), (_store.SaveCount, _reads));
        Assert.True(capture.IsCompleted);
    }

    [Theory]
    [InlineData("https://claude.ai/login")]
    [InlineData("https://claude.ai/login/app-google-auth")]
    [InlineData("https://claude.ai/oauth/authorize")]
    [InlineData("https://accounts.google.com/signin/v2")]
    [InlineData(null)]
    public async Task NoCookieIsReadWhileSigningInIsNotFinished(string? page)
    {
        using var capture = Running();

        Assert.Equal(ClaudeLoginCaptureResult.Nothing, await TakeAsync(capture, page));

        Assert.Equal(0, _reads);
        Assert.Null(_store.Saved);
    }

    [Fact]
    public async Task NothingIsTakenBeforeItStartsOrWhileItIsPaused()
    {
        using var capture = new ClaudeLoginCapture(_store);
        Assert.Equal(ClaudeLoginCaptureResult.Nothing, await TakeAsync(capture, HomePage));

        capture.Resume();
        capture.Pause();
        Assert.Equal(ClaudeLoginCaptureResult.Nothing, await TakeAsync(capture, HomePage));

        Assert.Equal(0, _reads);
        capture.Resume();
        Assert.Equal(ClaudeLoginCaptureResult.Saved, await TakeAsync(capture, HomePage));
    }

    [Fact]
    public async Task ASessionReadBeforeAPauseIsNotSavedAfterIt()
    {
        using var capture = Running();
        var cookies = new TaskCompletionSource<IReadOnlyList<ClaudeLoginCookieCandidate>>();
        var taking = capture.TryTakeAsync(HomePage, () => cookies.Task, CancellationToken.None);

        capture.Pause();
        var draining = capture.DrainAsync();
        Assert.False(draining.IsCompleted);
        cookies.SetResult(SignedIn);

        Assert.Equal(ClaudeLoginCaptureResult.Nothing, await taking);
        await draining;
        Assert.Null(_store.Saved);
    }

    [Fact]
    public async Task AFailedSaveIsReportedAndCanBeRepeated()
    {
        using var capture = Running();
        _store.SaveFailure = new IOException("private path");
        Assert.Equal(ClaudeLoginCaptureResult.SaveFailed, await TakeAsync(capture, HomePage));
        Assert.False(await capture.SaveAsync("sessionKey=x", CancellationToken.None));
        Assert.False(capture.IsCompleted);

        _store.SaveFailure = null;

        Assert.Equal(ClaudeLoginCaptureResult.Saved, await TakeAsync(capture, HomePage));
    }

    [Fact]
    public async Task ASessionFromTheSheetEndsTheCaptureToo()
    {
        using var capture = new ClaudeLoginCapture(_store);

        Assert.True(await capture.SaveAsync("sessionKey=sheet", CancellationToken.None));
        capture.Resume();
        Assert.Equal(ClaudeLoginCaptureResult.Nothing, await TakeAsync(capture, HomePage));

        Assert.Equal("sessionKey=sheet", _store.Saved);
    }

    private ClaudeLoginCapture Running()
    {
        var capture = new ClaudeLoginCapture(_store);
        capture.Resume();
        return capture;
    }

    private Task<ClaudeLoginCaptureResult> TakeAsync(ClaudeLoginCapture capture, string? page) =>
        capture.TryTakeAsync(
            page,
            () =>
            {
                _reads++;
                return Task.FromResult(SignedIn);
            },
            CancellationToken.None);
}

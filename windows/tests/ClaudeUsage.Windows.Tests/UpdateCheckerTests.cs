using System.Net.Http;
using ClaudeUsage.Core.Updates;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class UpdateCheckerTests
{
    private static readonly DateTimeOffset Start = new(2026, 7, 28, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeFeed _feed = new();
    private readonly FakePrompt _prompt = new();
    private readonly ManualTimeProvider _clock = new(Start);
    private readonly List<Uri> _opened = [];
    private readonly AppSettings _settings = new()
    {
        Language = AppLanguage.English,
        AutomaticUpdateChecks = true,
    };

    private int _saves;

    [Fact]
    public async Task AnAutomaticCheckOffersANewVersionOnce()
    {
        _feed.Releases = [Release("1.9.0")];
        using var checker = Checker();

        await checker.CheckAsync(manual: false);
        Assert.Equal(["v1.9.0"], _prompt.Asked);
        Assert.Equal("windows-v1.9.0", _settings.UpdatePromptedVersion);

        _clock.Advance(TimeSpan.FromHours(24));
        await checker.CheckAsync(manual: false);
        Assert.Equal(2, _feed.Calls);
        Assert.Equal(["v1.9.0"], _prompt.Asked);

        _clock.Advance(TimeSpan.FromHours(24));
        _feed.Releases = [Release("1.9.0"), Release("1.9.1")];
        await checker.CheckAsync(manual: false);
        Assert.Equal(["v1.9.0", "v1.9.1"], _prompt.Asked);
    }

    [Fact]
    public async Task AnAutomaticCheckWaitsADayAfterTheLastAttempt()
    {
        _settings.UpdateLastAttempt = Start - TimeSpan.FromHours(24) + TimeSpan.FromSeconds(1);
        using var checker = Checker();

        await checker.CheckAsync(manual: false);
        Assert.Equal(0, _feed.Calls);
        Assert.Equal(UpdateCheckStatus.NotChecked, checker.Status);
        Assert.Equal(string.Empty, checker.StatusText);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await checker.CheckAsync(manual: false);
        Assert.Equal(1, _feed.Calls);
    }

    [Fact]
    public async Task NoAutomaticRequestIsSentWhileTheOptionIsOff()
    {
        _settings.AutomaticUpdateChecks = false;
        using var checker = Checker();

        await checker.CheckAsync(manual: false);

        Assert.Equal(0, _feed.Calls);
        Assert.Null(_settings.UpdateLastAttempt);
    }

    [Fact]
    public async Task AManualCheckIgnoresTheDailyLimitAndIsRecorded()
    {
        _settings.AutomaticUpdateChecks = false;
        _settings.UpdateLastAttempt = Start.AddMinutes(-1);
        _settings.UpdatePromptedVersion = "windows-v1.9.0";
        _feed.Releases = [Release("1.9.0")];
        using var checker = Checker();

        await checker.CheckAsync(manual: true);

        Assert.Equal(Start, _settings.UpdateLastAttempt);
        Assert.Equal(["v1.9.0"], _prompt.Asked);
        Assert.Equal("v1.9.0 is available", checker.StatusText);
        Assert.True(_saves > 0);
    }

    [Fact]
    public async Task TheAttemptIsSavedBeforeTheRequestSoAFailureAlsoWaits()
    {
        _feed.Error = new HttpRequestException("offline");
        _feed.OnFetch = () =>
        {
            Assert.Equal(Start, _settings.UpdateLastAttempt);
            Assert.Equal(1, _saves);
        };
        using var checker = Checker();

        await checker.CheckAsync(manual: false);
        await checker.CheckAsync(manual: false);

        Assert.Equal(1, _feed.Calls);
        Assert.Equal(UpdateCheckStatus.Failed, checker.Status);
        Assert.Equal("Update check failed. Try again later.", checker.StatusText);
    }

    [Fact]
    public async Task AFailedCheckKeepsTheReleaseThatWasFound()
    {
        _feed.Releases = [Release("1.9.0")];
        using var checker = Checker();
        await checker.CheckAsync(manual: true);

        _feed.Error = new HttpRequestException("rate limit", null, System.Net.HttpStatusCode.Forbidden);
        await checker.CheckAsync(manual: true);

        Assert.Equal(UpdateCheckStatus.Failed, checker.Status);
        Assert.Equal("v1.9.0 is available", checker.AvailableText);
        Assert.Single(_prompt.Asked);
    }

    [Fact]
    public async Task ACurrentVersionClearsAnOldOffer()
    {
        _feed.Releases = [Release("1.9.0")];
        using var checker = Checker();
        await checker.CheckAsync(manual: true);

        _feed.Releases = [Release("1.8.2")];
        await checker.CheckAsync(manual: true);

        Assert.Equal(UpdateCheckStatus.Current, checker.Status);
        Assert.Equal("No installable update available.", checker.StatusText);
        Assert.Null(checker.AvailableUpdate);
        Assert.Null(checker.AvailableText);
    }

    [Fact]
    public async Task TheMacReleaseIsNeverOffered()
    {
        _feed.Releases = [Release("9.9.9") with { TagName = "v9.9.9" }];
        using var checker = Checker();

        await checker.CheckAsync(manual: true);

        Assert.Equal(UpdateCheckStatus.Current, checker.Status);
        Assert.Empty(_prompt.Asked);
    }

    [Fact]
    public async Task ACheckIsIgnoredWhileOneIsRunning()
    {
        _feed.Pending = new TaskCompletionSource();
        using var checker = Checker();

        var first = checker.CheckAsync(manual: true);
        Assert.True(checker.IsChecking);
        Assert.Equal("Checking…", checker.StatusText);
        await checker.CheckAsync(manual: true);
        Assert.Equal(1, _feed.Calls);

        _feed.Pending.SetResult();
        await first;
        Assert.False(checker.IsChecking);
    }

    [Fact]
    public async Task OnlyAcceptingTheQuestionOpensTheReleasePage()
    {
        _feed.Releases = [Release("1.9.0")];
        using var checker = Checker();
        await checker.CheckAsync(manual: true);
        Assert.Empty(_opened);

        _prompt.Answer = () => Task.FromResult(true);
        await checker.PresentAsync();

        Assert.Equal(
            ["https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v1.9.0"],
            _opened.Select(address => address.AbsoluteUri));
    }

    [Fact]
    public async Task ASecondRequestBringsTheOpenQuestionForward()
    {
        var answer = new TaskCompletionSource<bool>();
        _prompt.Answer = () => answer.Task;
        _feed.Releases = [Release("1.9.0")];
        using var checker = Checker();

        var first = checker.CheckAsync(manual: true);
        Assert.False(checker.IsChecking);
        await checker.PresentAsync();
        await checker.CheckAsync(manual: true);
        Assert.Single(_prompt.Asked);
        Assert.Equal(2, _prompt.Activations);

        answer.SetResult(true);
        await first;
        Assert.Single(_opened);
    }

    [Fact]
    public async Task ThereIsNothingToPresentWithoutAnUpdate()
    {
        using var checker = Checker();

        await checker.PresentAsync();

        Assert.Empty(_prompt.Asked);
    }

    [Fact]
    public async Task ADevelopmentBuildIsNeverOfferedAnUpdate()
    {
        _feed.Releases = [Release("1.9.0")];
        using var checker = Checker("0.1.0-alpha");

        await checker.CheckAsync(manual: true);

        Assert.Equal(UpdateCheckStatus.Current, checker.Status);
    }

    [Fact]
    public async Task TheLoopChecksAtLaunchAndThenOnceADay()
    {
        using var checker = Checker();

        checker.Start();
        checker.Start();
        Assert.Equal(1, _feed.Calls);

        for (var hour = 1; hour < 24; hour++)
        {
            _clock.Advance(UpdateChecker.LoopInterval);
            await Task.Yield();
        }

        Assert.Equal(1, _feed.Calls);
        _clock.Advance(UpdateChecker.LoopInterval);
        await WaitUntilAsync(() => _feed.Calls == 2);
    }

    [Fact]
    public void TurningTheOptionOnChecksAtOnceInARunningApp()
    {
        _settings.AutomaticUpdateChecks = false;
        using var checker = Checker();
        _settings.AutomaticUpdateChecks = true;
        Assert.Equal(0, _feed.Calls);

        _settings.AutomaticUpdateChecks = false;
        checker.Start();
        Assert.Equal(0, _feed.Calls);
        _settings.AutomaticUpdateChecks = true;

        Assert.Equal(1, _feed.Calls);
    }

    [Fact]
    public async Task ClosingTheAppStopsARunningCheckWithoutAQuestion()
    {
        _feed.Pending = new TaskCompletionSource();
        _feed.Releases = [Release("1.9.0")];
        var checker = Checker();
        var check = checker.CheckAsync(manual: true);

        checker.Dispose();
        _feed.Pending.SetResult();
        await check;
        await checker.CheckAsync(manual: true);

        Assert.Empty(_prompt.Asked);
        Assert.Equal(1, _feed.Calls);
    }

    [Fact]
    public async Task TheStatusFollowsALaterLanguageChange()
    {
        using var checker = Checker();
        await checker.CheckAsync(manual: true);
        var notified = false;
        checker.PropertyChanged += (_, _) => notified = true;

        _settings.Language = AppLanguage.Korean;

        Assert.True(notified);
        Assert.Equal("설치 가능한 새 버전이 없습니다.", checker.StatusText);
    }

    private UpdateChecker Checker(string installedVersion = "1.8.2") => new(
        _settings,
        new UpdateCheckerServices(_feed, _prompt, _opened.Add, () => _saves++),
        installedVersion,
        _clock);

    private static PublishedRelease Release(string version) => new(
        $"windows-v{version}",
        $"https://github.com/jaewoo4200/ClaudeUsage/releases/tag/windows-v{version}",
        Draft: false,
        Prerelease: false,
        [new PublishedReleaseAsset(WindowsReleaseSelector.PortableAssetName(version), 4000)]);

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 500 && !condition(); attempt++)
        {
            await Task.Delay(10);
        }

        Assert.True(condition());
    }

    private sealed class FakeFeed : IReleaseFeed
    {
        public IReadOnlyList<PublishedRelease> Releases { get; set; } = [];

        public Exception? Error { get; set; }

        public Action? OnFetch { get; set; }

        public TaskCompletionSource? Pending { get; set; }

        public int Calls { get; private set; }

        public async Task<IReadOnlyList<PublishedRelease>> FetchAsync(CancellationToken cancellationToken)
        {
            Calls++;
            OnFetch?.Invoke();
            if (Pending is { } pending)
            {
                await pending.Task;
            }

            return Error is { } error ? throw error : Releases;
        }
    }

    private sealed class FakePrompt : IUpdatePrompt
    {
        public Func<Task<bool>> Answer { get; set; } = () => Task.FromResult(false);

        public List<string> Asked { get; } = [];

        public int Activations { get; private set; }

        public Task<bool> AskAsync(string installedVersion, AvailableUpdate update)
        {
            Assert.Equal("1.8.2", installedVersion);
            Asked.Add(update.DisplayVersion);
            return Answer();
        }

        public void Activate() => Activations++;
    }
}

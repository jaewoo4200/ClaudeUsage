using System.IO;
using System.Text.Json;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Notifications;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class NotificationStateStoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private readonly TemporaryFolder _folder = new();

    private string StatePath => _folder.PathOf("state.json");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void ThresholdsPersistAcrossRestarts()
    {
        var store = new NotificationStateStore(StatePath);
        Assert.Equal([UsageAlertKind.Warning], Observe(80));
        Assert.Empty(Observe(80));
        Assert.Equal([UsageAlertKind.Critical], Observe(92));

        UsageAlertKind[] Observe(double utilization)
        {
            var decision = UsageAlertPolicy.Success(
                store.Load(),
                UsageProvider.Claude,
                [new AlertMetric("five_hour", "5-hour", utilization, Now.AddMinutes(30))],
                Now,
                usageEnabled: true,
                resetEnabled: true);
            store.Save(decision.State);
            return [.. decision.Alerts.Select(alert => alert.Kind)];
        }
    }

    [Fact]
    public void TheFileHoldsTheLastReadingAndTheFailures()
    {
        var state = UsageAlertPolicy.Failure(
            UsageAlertPolicy.Success(
                UsageAlertState.Empty,
                UsageProvider.Claude,
                [new AlertMetric("five_hour", "5-hour", 72, Now.AddMinutes(30))],
                Now,
                usageEnabled: true,
                resetEnabled: true).State,
            UsageProvider.Codex,
            loginRequired: true).State;

        new NotificationStateStore(StatePath).Save(state);

        using var file = JsonDocument.Parse(File.ReadAllBytes(StatePath));
        var counter = file.RootElement.GetProperty("counters").GetProperty("claude/five_hour");
        Assert.Equal(72, counter.GetProperty("utilization").GetDouble());
        Assert.Equal(Now.AddMinutes(30), counter.GetProperty("resetsAt").GetDateTimeOffset());
        Assert.Equal(Now, counter.GetProperty("observedAt").GetDateTimeOffset());
        Assert.Equal(70, counter.GetProperty("notifiedLevel").GetInt32());
        var failure = file.RootElement.GetProperty("failures").GetProperty("codex");
        Assert.Equal(1, failure.GetProperty("count").GetInt32());
        Assert.True(failure.GetProperty("notifiedLogin").GetBoolean());
        Assert.False(failure.GetProperty("notifiedConnection").GetBoolean());
        Assert.DoesNotContain("5-hour", File.ReadAllText(StatePath), StringComparison.Ordinal);
        Assert.Equal([StatePath], Directory.GetFiles(_folder.FullName));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"counters\":null,\"failures\":null}")]
    [InlineData("{\"counters\":{\"claude/five_hour\":null},\"failures\":{\"claude\":null}}")]
    public void AnUnreadableStateStartsOver(string content)
    {
        File.WriteAllText(StatePath, content);

        var state = new NotificationStateStore(StatePath).Load();

        Assert.Empty(state.Counters);
        Assert.Empty(state.Failures);
    }

    [Fact]
    public void AMissingFileStartsOver() =>
        Assert.Same(UsageAlertState.Empty, new NotificationStateStore(StatePath).Load());

    [Fact]
    public void AFailedWriteIsNotRaised()
    {
        Directory.CreateDirectory(StatePath);

        new NotificationStateStore(StatePath).Save(UsageAlertState.Empty);

        Assert.True(Directory.Exists(StatePath));
    }
}

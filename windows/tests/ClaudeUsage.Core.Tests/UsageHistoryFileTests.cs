using System.Text.Json;
using ClaudeUsage.Core.History;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Core.Tests;

public sealed class UsageHistoryFileTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 14, 30, 0, TimeSpan.FromHours(9));

    private readonly TemporaryHistoryFile _file = new();

    public void Dispose() => _file.Dispose();

    [Fact]
    public void GeminiSurvivesSaveAndReload()
    {
        _file.CreateStore().Record(new UsageHistorySnapshot(geminiFiveHour: 10, geminiWeekly: 84), Now, force: true);

        var sample = Assert.Single(_file.CreateStore().Samples);

        Assert.Equal(Now, sample.Timestamp);
        Assert.Equal(10, sample.GeminiFiveHour);
        Assert.Equal(84, sample.GeminiWeekly);
        Assert.Equal(UsageProvider.Gemini, sample.Snapshot.PressureSource?.Provider);
        Assert.Equal(PetMood.Sleepy, PetMoodResolver.Resolve(sample.Snapshot));
        Assert.Null(sample.Snapshot.TodayTokens);
        Assert.Null(sample.Snapshot.Visible(false, false, false).Pressure);
    }

    [Fact]
    public void FileUsesTheMacKeyNamesAndOmitsMissingValues()
    {
        _file.CreateStore().Record(
            new UsageHistorySnapshot(openAIFiveHour: 12, geminiFiveHour: 10, geminiWeekly: 84),
            Now,
            force: true);

        using var document = JsonDocument.Parse(File.ReadAllText(_file.FilePath));
        var row = Assert.Single(document.RootElement.EnumerateArray());

        Assert.Equal(
            ["geminiFiveHour", "geminiWeekly", "openAIFiveHour", "timestamp"],
            row.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal("2026-12-24T14:30:00+09:00", row.GetProperty("timestamp").GetString());
    }

    [Fact]
    public void FileFromBeforeGeminiKeepsItsReadings()
    {
        File.WriteAllText(_file.FilePath, """[{"timestamp":"2026-07-01T08:00:00+09:00","claudeWeekly":14}]""");

        var sample = Assert.Single(_file.CreateStore().Samples);

        Assert.Null(sample.GeminiWeekly);
        Assert.Equal(14, sample.Snapshot.Pressure);
    }

    [Fact]
    public void FileCopiedFromAMacLoads()
    {
        File.WriteAllText(
            _file.FilePath,
            """[{"claudeFiveHour":12,"claudeWeekly":8,"timestamp":820000000.5},{"claudeWeekly":14,"timestamp":0}]""");

        var samples = _file.CreateStore().Samples;

        Assert.Equal(
            [
                new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero),
                DateTimeOffset.FromUnixTimeMilliseconds((978_307_200L + 820_000_000L) * 1000 + 500),
            ],
            samples.Select(sample => sample.Timestamp));
        Assert.Equal([14d, 12d], samples.Select(sample => sample.Snapshot.Pressure!.Value));
        Assert.All(samples, sample => Assert.Empty(sample.Snapshot.ClaudeModelCounters));
    }

    [Fact]
    public void WeeklyBreakdownIsNeverALimit()
    {
        const string Stored = """
            [{"timestamp":0,"claudeWeekly":35,"claudeModelMaximum":26,"claudeModelCounters":[
              {"id":"seven_day_breakdown","label":"Breakdown","utilization":0},
              {"id":"seven_day_fable","label":"Claude Fable","utilization":26}]}]
            """;
        File.WriteAllText(_file.FilePath, Stored);

        var loaded = Assert.Single(_file.CreateStore().Samples);
        var fresh = new UsageHistorySnapshot(
            claudeWeekly: 35,
            claudeModelCounters: [new UsageHistoryCounter("seven_day_breakdown", "Breakdown", 99)]);

        Assert.Equal("seven_day_fable", Assert.Single(loaded.ClaudeModelCounters!).Id);
        Assert.Equal(35, loaded.Snapshot.Pressure);
        Assert.Empty(fresh.ClaudeModelCounters);
        Assert.Equal(35, fresh.Pressure);
    }

    [Theory]
    [InlineData("""[{"timestamp":"yesterday","claudeWeekly":14}]""")]
    [InlineData("""[{"timestamp":1e300,"claudeWeekly":14}]""")]
    [InlineData("""[{"timestamp":true,"claudeWeekly":14}]""")]
    [InlineData("""[{"timestamp":""")]
    public void UnreadableFileStartsAnEmptyHistory(string content)
    {
        File.WriteAllText(_file.FilePath, content);

        var store = _file.CreateStore();

        Assert.Empty(store.Samples);
        Assert.True(store.Record(new UsageHistorySnapshot(claudeWeekly: 20), Now));
        Assert.Single(_file.CreateStore().Samples);
    }

    [Theory]
    [InlineData("1e400")]
    [InlineData("-1e400")]
    public void AnImpossiblyLargeNumberIsNoReading(string number)
    {
        // The expired first sample makes the store save the file while it opens.
        var now = DateTimeOffset.Now;
        File.WriteAllText(
            _file.FilePath,
            $$"""
            [{"timestamp":"{{now.AddDays(-30):O}}","claudeWeekly":5},
             {"timestamp":"{{now:O}}","claudeFiveHour":{{number}},"claudeWeekly":8,"claudeModelCounters":[
               {"id":"huge","label":"Huge","utilization":{{number}}},
               {"id":"seven_day_fable","label":"Claude Fable","utilization":7}]}]
            """);

        var store = new UsageHistoryStore(_file.FilePath);

        Assert.Null(store.LastPersistenceError);
        var saved = Assert.Single(_file.CreateStore().Samples);
        Assert.Null(saved.ClaudeFiveHour);
        Assert.Equal(8, saved.Snapshot.Pressure);
        Assert.Equal("seven_day_fable", Assert.Single(saved.ClaudeModelCounters!).Id);
    }

    [Fact]
    public void AFileThatAnotherProgramHoldsOpenStillLoads()
    {
        Record(_file.CreateStore(), 10, minute: 0);
        using var other = new FileStream(
            _file.FilePath,
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.ReadWrite | FileShare.Delete);

        Assert.Equal([10d], Pressures(_file.CreateStore()));
    }

    [Fact]
    public void AFileThatCannotBeReadAtLaunchIsReadBeforeItIsReplaced()
    {
        var earlier = _file.CreateStore();
        Record(earlier, 10, minute: 0);
        Record(earlier, 20, minute: 5);
        UsageHistoryStore store;
        using (Lock())
        {
            store = _file.CreateStore();
            Record(store, 30, minute: 10);

            Assert.Equal([30d], Pressures(store));
            Assert.NotNull(store.LastPersistenceError);
        }

        Assert.Equal([10d, 20d], Pressures(_file.CreateStore()));

        Record(store, 40, minute: 15);

        Assert.Equal([10d, 20d, 30d, 40d], Pressures(store));
        Assert.Equal([10d, 20d, 30d, 40d], Pressures(_file.CreateStore()));
        Assert.Null(store.LastPersistenceError);
    }

    [Fact]
    public void ClearingAFileThatCouldNotBeReadKeepsItsSamplesFromComingBack()
    {
        Record(_file.CreateStore(), 10, minute: 0);
        UsageHistoryStore store;
        using (Lock())
        {
            store = _file.CreateStore();
            Assert.Throws<IOException>(store.Clear);
        }

        Record(store, 20, minute: 5);

        Assert.Equal([20d], Pressures(store));
        Assert.Equal([20d], Pressures(_file.CreateStore()));
    }

    [Fact]
    public void ReplacingClaudeTokensKeepsEveryOtherReading()
    {
        var snapshot = new UsageHistorySnapshot(
            claudeFiveHour: 1,
            openAIWeekly: 2,
            claudeTodayTokens: 10,
            openAITodayTokens: 20,
            geminiFiveHour: 3,
            geminiWeekly: 4).WithClaudeTodayTokens(null);

        Assert.Null(snapshot.ClaudeTodayTokens);
        Assert.Equal(20, snapshot.OpenAITodayTokens);
        Assert.Equal((1d, 2d), (snapshot.ClaudeFiveHour, snapshot.OpenAIWeekly));
        Assert.Equal((3d, 4d), (snapshot.GeminiFiveHour, snapshot.GeminiWeekly));
    }

    [Fact]
    public void HidingAProviderRemovesAllOfItsReadings()
    {
        var snapshot = new UsageHistorySnapshot(
            claudeFiveHour: 1,
            claudeWeekly: 2,
            claudeModelMaximum: 3,
            openAIFiveHour: 4,
            openAIWeekly: 5,
            openAIModelMaximum: 6,
            claudeTodayTokens: 7,
            openAITodayTokens: 8,
            claudeModelCounters: [new UsageHistoryCounter("a", "A", 3)],
            openAIModelCounters: [new UsageHistoryCounter("b", "B", 6)],
            geminiFiveHour: 9,
            geminiWeekly: 10);

        Assert.All(
            snapshot.Visible(showClaude: true, showCodex: false, showGemini: false).PressureSources,
            source => Assert.Equal(UsageProvider.Claude, source.Provider));
        Assert.All(
            snapshot.Visible(showClaude: false, showCodex: true, showGemini: false).PressureSources,
            source => Assert.Equal(UsageProvider.Codex, source.Provider));
        Assert.Equal(
            ["gemini-weekly", "gemini-five-hour"],
            snapshot.Visible(showClaude: false, showCodex: false).PressureSources.Select(source => source.Id));
        Assert.Null(snapshot.Visible(showClaude: true, showCodex: false).TodayTokens);
    }

    private static void Record(UsageHistoryStore store, double weekly, int minute) =>
        Assert.True(store.Record(new UsageHistorySnapshot(claudeWeekly: weekly), Now.AddMinutes(minute)));

    private static IEnumerable<double> Pressures(UsageHistoryStore store) =>
        store.Samples.Select(sample => sample.Snapshot.Pressure!.Value);

    private FileStream Lock() => new(_file.FilePath, FileMode.Open, FileAccess.Read, FileShare.None);
}

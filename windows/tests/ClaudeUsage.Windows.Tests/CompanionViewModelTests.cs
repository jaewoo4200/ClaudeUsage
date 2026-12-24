using System.Windows;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using static ClaudeUsage.Windows.Tests.CompanionTestHost;

namespace ClaudeUsage.Windows.Tests;

public sealed class CompanionViewModelTests
{
    // 1,800,000,000 seconds is the first message of the calm mood after "waiting" in turn 0.
    private static readonly DateTimeOffset TurnZero = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    [Fact]
    public void WithoutAReadingTheCompanionWaits()
    {
        using var fixture = new Fixture();

        Assert.Equal(PetMood.Waiting, fixture.Model.Mood);
        Assert.Equal(0, fixture.Model.Pressure);
        Assert.Equal("Waiting", fixture.Model.MoodTitle);
        Assert.Equal("Waiting for a usage source", fixture.Model.BubbleText);
        Assert.Equal("No history yet", fixture.Model.SummaryDetailText);
        Assert.Equal("No history yet", fixture.Model.DetailText);
    }

    [Fact]
    public void AReadingInTheStoreReachesTheCompanionByItself()
    {
        using var fixture = new Fixture();

        fixture.ShowClaude(fiveHour: 62);

        Assert.Equal(PetMood.Focused, fixture.Model.Mood);
        Assert.Equal(62, fixture.Model.Pressure);
        Assert.Equal("Current pressure 62%", fixture.Model.SummaryDetailText);
        Assert.Equal("Now 62%", fixture.Model.DetailText);
    }

    [Fact]
    public void CodexAndGeminiCountUnlessTheyAreHidden()
    {
        using var fixture = new Fixture();
        fixture.ShowClaude(fiveHour: 30);
        fixture.Store.Codex = ProviderState<OpenAIUsageData>.Loaded(UsageSamples.Codex());
        Assert.Equal(45, fixture.Model.Pressure);

        fixture.Settings.GeminiVisible = true;
        fixture.Store.Gemini = ProviderState<GeminiUsageData>.Loaded(UsageSamples.Gemini(fiveHour: 94));
        Assert.Equal(94, fixture.Model.Pressure);
        Assert.Equal(PetMood.Tired, fixture.Model.Mood);

        fixture.Settings.GeminiVisible = false;
        Assert.Equal(45, fixture.Model.Pressure);
        Assert.Equal(PetMood.Calm, fixture.Model.Mood);
    }

    [Fact]
    public void TheSmallLinePrefersTokensAndThenTheRate()
    {
        using var fixture = new Fixture();
        fixture.ShowClaude(fiveHour: 30);

        fixture.SetTrend(new UsageTrend([20, 28], 8, 3.5, 2_500, false));
        Assert.Equal("1h +2.5K tokens", fixture.Model.SummaryDetailText);
        Assert.Equal("1h +2.5K tokens", fixture.Model.DetailText);
        Assert.Equal([20d, 28d], fixture.Model.TrendPoints);

        fixture.SetTrend(new UsageTrend([20, 28], 8, 3.5, null, false));
        Assert.Equal("1h +3.5%p", fixture.Model.DetailText);
    }

    [Fact]
    public void AResetRefreshesTheCompanion()
    {
        using var fixture = new Fixture();
        fixture.ShowClaude(fiveHour: 10);

        fixture.SetTrend(new UsageTrend([8, 10], 2, 8, null, true));

        Assert.Equal(PetMood.Refreshed, fixture.Model.Mood);
    }

    [Fact]
    public void WhileHistoryIsOffTheTrendIsNotEvenAskedFor()
    {
        using var fixture = new Fixture();
        fixture.ShowClaude(fiveHour: 30);
        fixture.SetTrend(new UsageTrend([20, 28], 8, 3.5, 2_500, true));
        var asked = fixture.TrendRequests;

        fixture.Settings.UsageHistoryEnabled = false;

        Assert.Equal(asked, fixture.TrendRequests);
        Assert.Empty(fixture.Model.TrendPoints);
        Assert.Equal(PetMood.Calm, fixture.Model.Mood);
        Assert.Equal("Now 30%", fixture.Model.DetailText);
    }

    [Fact]
    public void MessagesTakeTurnsEveryFiveMinutesInTheNameOfTheCompanion()
    {
        using var fixture = new Fixture(AppLanguage.Korean);
        fixture.Settings.SelectedCompanion = CompanionKind.Pico;
        Assert.Equal("연결을 기다리고 있어요", fixture.Model.BubbleText);

        fixture.Clock.Advance(TimeSpan.FromMinutes(10));
        fixture.Model.Refresh();
        Assert.Equal("Pico가 조용히 대기 중이에요", fixture.Model.BubbleText);

        fixture.Settings.Language = AppLanguage.English;
        Assert.Equal("Pico is standing by quietly", fixture.Model.BubbleText);
        Assert.Equal("Pico, Waiting, Pico is standing by quietly", fixture.Model.AccessibilityLabel);
    }

    [Fact]
    public void SettingsReachTheCompanionAtOnce()
    {
        using var fixture = new Fixture();
        fixture.ShowClaude(fiveHour: 42);
        Assert.Equal(PetMood.Calm, fixture.Model.Mood);

        fixture.Settings.CompanionSensitivity = MimoSensitivity.Responsive;
        fixture.Settings.CompanionAnimationMode = MimoAnimationMode.Lively;
        fixture.Settings.SelectedCompanion = CompanionKind.Codex;
        fixture.Settings.FloatingWidgetVisible = false;
        fixture.Settings.CompanionEnabled = false;

        Assert.Equal(PetMood.Focused, fixture.Model.Mood);
        Assert.Equal(MimoAnimationMode.Lively, fixture.Model.AnimationMode);
        Assert.Equal(CompanionKind.Codex, fixture.Model.SelectedCompanion);
        Assert.Equal(CompanionKind.Codex.DisplayName(), fixture.Model.SelectedCompanionName);
        Assert.False(fixture.Model.IsWidgetMotionAllowed);
        Assert.False(fixture.Model.ShowCompanion);
    }

    [Fact]
    public void OnlyWhatChangedIsAnnounced()
    {
        using var fixture = new Fixture();
        fixture.ShowClaude(fiveHour: 30);
        fixture.SetTrend(new UsageTrend([20, 28], 8, 3.5, null, false));
        var announced = new List<string?>();
        fixture.Model.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        // An equal trend in a new object is what the history returns for every reading.
        fixture.SetTrend(new UsageTrend([20, 28], 8, 3.5, null, false));
        Assert.DoesNotContain(nameof(CompanionViewModel.TrendPoints), announced);
        Assert.DoesNotContain(nameof(CompanionViewModel.Mood), announced);
        announced.Clear();

        fixture.ShowClaude(fiveHour: 31);
        Assert.Contains(nameof(CompanionViewModel.Pressure), announced);
        Assert.DoesNotContain(nameof(CompanionViewModel.Mood), announced);
        Assert.DoesNotContain(nameof(CompanionViewModel.BubbleText), announced);
    }

    [Fact]
    public void ADisposedModelNoLongerListens()
    {
        var fixture = new Fixture();
        fixture.Dispose();

        fixture.ShowClaude(fiveHour: 62);
        fixture.Settings.SelectedCompanion = CompanionKind.Pico;

        Assert.Equal(PetMood.Waiting, fixture.Model.Mood);
        Assert.Equal(CompanionKind.Mimo, fixture.Model.SelectedCompanion);
    }

    [Fact]
    public void EveryCompanionHasADescriptionInBothLanguages()
    {
        foreach (var language in new[] { AppLanguage.Korean, AppLanguage.English })
        {
            using var fixture = new Fixture(language);

            Assert.Equal(Enum.GetValues<CompanionKind>(), fixture.Model.CompanionOptions.Select(option => option.Kind));
            Assert.All(
                fixture.Model.CompanionOptions,
                option => Assert.DoesNotContain("companion_", option.Description));
        }
    }

    [Theory]
    [InlineData(CompanionPresentationMode.Summary, 58, "Current pressure 30%")]
    [InlineData(CompanionPresentationMode.Compact, 66, "Now 30%")]
    [InlineData(CompanionPresentationMode.Wide, 78, "Now 30%")]
    public void APanelFillsEachLayoutFromTheModel(
        CompanionPresentationMode layout,
        double avatarSize,
        string detail)
    {
        WpfTestHost.Run(() =>
        {
            using var fixture = new Fixture();
            fixture.ShowClaude(fiveHour: 30);
            fixture.Settings.SelectedCompanion = CompanionKind.Bori;
            var panel = new CompanionPanel { ViewModel = fixture.Model, Layout = layout, Resources = Theme() };

            Layout(panel, 298);
            Pump();

            var companion = panel.Companion;
            Assert.Equal(avatarSize, companion.AvatarSize);
            Assert.Equal(CompanionKind.Bori, companion.Companion);
            Assert.Equal(PetMood.Calm, companion.Mood);
            Assert.Equal(30, companion.Pressure);
            Assert.Equal("Bori", companion.NameText.Text);
            Assert.Equal("Calm", companion.MoodText.Text);
            Assert.Equal(detail, companion.DetailMessage.Text);
        });
    }

    [Fact]
    public void APanelTakesNoSpaceWhileTheCompanionIsOff()
    {
        WpfTestHost.Run(() =>
        {
            using var fixture = new Fixture();
            var panel = new CompanionPanel { ViewModel = fixture.Model, Resources = Theme() };
            Layout(panel, 204);
            Assert.True(panel.ActualHeight > 0);

            fixture.Settings.CompanionEnabled = false;
            Layout(panel, 204);

            Assert.Equal(Visibility.Collapsed, panel.Visibility);
            Assert.Equal(0, panel.DesiredSize.Height);
        });
    }

    [Theory]
    [InlineData(CompanionPresentationMode.Summary, true)]
    [InlineData(CompanionPresentationMode.Compact, false)]
    [InlineData(CompanionPresentationMode.Wide, false)]
    public void ASwitchedOffWidgetOnlyStopsTheWidgetCompanions(CompanionPresentationMode layout, bool isAllowed)
    {
        WpfTestHost.Run(() =>
        {
            using var fixture = new Fixture();
            fixture.Settings.FloatingWidgetVisible = false;
            var panel = new CompanionPanel { ViewModel = fixture.Model, Layout = layout, Resources = Theme() };

            Layout(panel, 298);
            Pump();

            Assert.Equal(isAllowed, panel.Companion.IsMotionAllowed);
        });
    }

    [Fact]
    public void APanelThatAppearsAgainShowsTheMessageOfThatMoment()
    {
        WpfTestHost.Run(() =>
        {
            using var fixture = new Fixture();
            var panel = new CompanionPanel { ViewModel = fixture.Model };
            var window = Open(panel);
            var first = panel.Companion.MessageText.Text;
            window.Hide();
            fixture.Clock.Advance(TimeSpan.FromMinutes(5));

            window.Show();
            Pump();

            Assert.NotEqual(first, panel.Companion.MessageText.Text);
            Assert.Equal(fixture.Model.BubbleText, panel.Companion.MessageText.Text);
            window.Close();
        });
    }

    private sealed class Fixture : IDisposable
    {
        private UsageTrend _trend = UsageTrend.Empty;

        public Fixture(AppLanguage language = AppLanguage.English)
        {
            Settings = new AppSettings
            {
                Language = language,
                UsageHistoryEnabled = true,
                FloatingWidgetVisible = true,
            };
            Clock = new ManualTimeProvider(TurnZero);
            Store = new UsageStore(Settings, Clock);
            Model = new CompanionViewModel(Store, () =>
            {
                TrendRequests++;
                return _trend;
            });
        }

        public AppSettings Settings { get; }

        public ManualTimeProvider Clock { get; }

        public UsageStore Store { get; }

        public CompanionViewModel Model { get; }

        public int TrendRequests { get; private set; }

        public void ShowClaude(double fiveHour) => Store.Claude =
            ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour));

        public void SetTrend(UsageTrend trend)
        {
            _trend = trend;
            Store.NotifyChanged();
        }

        public void Dispose()
        {
            Model.Dispose();
            Store.Dispose();
        }
    }
}

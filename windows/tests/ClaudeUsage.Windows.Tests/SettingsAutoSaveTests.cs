using System.Windows.Threading;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class SettingsAutoSaveTests
{
    private readonly AppSettings _settings = new();
    private int _saves;
    private bool _canSave = true;

    [Fact]
    public void SeveralChangesMadeAtOnceAreWrittenOnce() => WpfTestHost.Run(() =>
    {
        using var autoSave = Create();

        _settings.Theme = ThemeKind.Aura;
        _settings.SetProviderVisible(UsageProvider.Gemini, true);
        _settings.WidgetLayout = WidgetLayoutMode.Separate;
        Assert.Equal(0, _saves);
        Settle();

        Assert.Equal(1, _saves);
    });

    [Fact]
    public void AFailureIsReportedUntilALaterSaveSucceeds() => WpfTestHost.Run(() =>
    {
        using var autoSave = Create();
        var reports = 0;
        autoSave.PropertyChanged += (_, _) => reports++;

        _canSave = false;
        _settings.Theme = ThemeKind.Halo;
        Settle();
        var failed = autoSave.HasError;
        _canSave = true;
        _settings.Theme = ThemeKind.Donut;
        Settle();

        Assert.True(failed);
        Assert.False(autoSave.HasError);
        Assert.Equal(2, reports);
    });

    [Fact]
    public void SavingNowReplacesTheWaitingSave() => WpfTestHost.Run(() =>
    {
        using var autoSave = Create();

        _settings.Theme = ThemeKind.Toss;
        var isSaved = autoSave.SaveNow();
        Settle();

        Assert.True(isSaved);
        Assert.Equal(1, _saves);
    });

    [Fact]
    public void AWaitingChangeIsWrittenBeforeTheAppEnds() => WpfTestHost.Run(() =>
    {
        var autoSave = Create();

        _settings.Theme = ThemeKind.Toss;
        autoSave.Dispose();
        autoSave.Dispose();
        _settings.Theme = ThemeKind.Aura;
        Settle();

        Assert.Equal(1, _saves);
    });

    [Fact]
    public void WritingTheFileDoesNotCauseAnotherSave() => WpfTestHost.Run(() =>
    {
        using var folder = new TemporaryFolder();
        var path = folder.PathOf("settings.json");
        using var autoSave = new SettingsAutoSave(_settings, settings =>
        {
            Assert.True(++_saves <= 2, "A save caused another one.");
            return SettingsStore.Save(settings, path, DateTimeOffset.UnixEpoch);
        });

        _settings.Theme = ThemeKind.Aura;
        Settle();
        var savesAfterChange = _saves;
        _settings.WidgetPositions[WidgetPositionKeys.Combined] = new WidgetWindowPosition { Left = 1, Top = 2 };
        autoSave.SaveNow();
        Settle();

        Assert.Equal((1, 2), (savesAfterChange, _saves));
    });

    private SettingsAutoSave Create() => new(_settings, _ =>
    {
        _saves++;
        return _canSave;
    });

    private static void Settle() =>
        Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
}

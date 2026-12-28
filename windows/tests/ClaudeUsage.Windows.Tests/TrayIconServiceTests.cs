using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.Services.Tray;
using ClaudeUsage.Windows.ViewModels;
using Forms = System.Windows.Forms;

namespace ClaudeUsage.Windows.Tests;

public sealed class TrayIconServiceTests
{
    private static readonly TaskbarAppearance DarkTaskbar = new(IsLight: false, ContrastColor: null, 16);

    [Fact]
    public void TheMenuAndTheTooltipAreReadyBeforeTheFirstIconAppears() => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture();
        var backend = new RecordingTrayIconBackend();

        using var service = new TrayIconService(fixture.Context, backend, () => DarkTaskbar);

        Assert.Equal(["menu", "tooltip", "show Claude 37", "show Codex 12"], backend.Operations);
        Assert.Equal("Claude 37%, Codex 12%", backend.Tooltip);
    });

    [Theory]
    [InlineData(AppLanguage.English, "Open usage|Show widget|Refresh|Sign in to Claude|Choose Codex executable|Start with Windows|Settings|Quit")]
    [InlineData(AppLanguage.Korean, "사용량 열기|위젯 켜기|새로 고침|Claude 로그인|Codex 실행 파일 선택|Windows 시작 시 실행|설정|종료")]
    public void TheMenuKeepsTheEntriesOfTheWindowsApp(AppLanguage language, string texts)
    {
        var menu = TrayMenu.For(new AppSettings { Language = language, StartWithWindows = true });

        Assert.Equal(Enum.GetValues<TrayMenuCommand>(), menu.Select(entry => entry.Command));
        Assert.Equal(texts.Split('|'), menu.Select(entry => entry.Text));
        Assert.Equal(TrayMenuCommand.ToggleStartWithWindows, Assert.Single(menu, entry => entry.IsChecked).Command);
        Assert.Equal(
            [TrayMenuCommand.ClaudeLogin, TrayMenuCommand.Quit],
            menu.Where(entry => entry.StartsGroup).Select(entry => entry.Command));
    }

    [Fact]
    public void TheMenuFollowsTheSettings() => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture();
        var backend = new RecordingTrayIconBackend();
        using var service = new TrayIconService(fixture.Context, backend, () => DarkTaskbar);

        fixture.Settings.FloatingWidgetVisible = true;
        fixture.Settings.StartWithWindows = true;
        Assert.Equal("Hide widget", backend.Menu[1].Text);
        Assert.True(backend.Menu[5].IsChecked);

        fixture.Settings.Language = AppLanguage.Korean;
        Assert.Equal("위젯 숨기기", backend.Menu[1].Text);
    });

    [Fact]
    public void AClickOpensOrClosesTheFlyoutAndNothingElse()
    {
        var actions = new RecordingAppActions();
        var backend = new RecordingTrayIconBackend();
        using var controller = new TrayIconController(backend, actions);

        backend.RaiseClick();

        Assert.Equal([nameof(IAppActions.ToggleFlyout)], actions.Calls);
    }

    [Fact]
    public void EveryMenuEntryStartsItsAction()
    {
        var actions = new RecordingAppActions();
        var backend = new RecordingTrayIconBackend();
        using var controller = new TrayIconController(backend, actions);

        foreach (var command in Enum.GetValues<TrayMenuCommand>())
        {
            backend.RaiseCommand(command);
        }

        Assert.Equal(
            [
                nameof(IAppActions.ShowFlyout),
                nameof(IAppActions.ToggleWidgets),
                nameof(IAppActions.Refresh),
                nameof(IAppActions.OpenClaudeLogin),
                nameof(IAppActions.ChooseCodexExecutable),
                nameof(IAppActions.ToggleStartWithWindows),
                nameof(IAppActions.OpenSettings),
                nameof(IAppActions.Quit),
            ],
            actions.Calls);
    }

    [Fact]
    public void OnlyAChangedIconIsDrawnAgain() => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture();
        var backend = new RecordingTrayIconBackend();
        using var service = new TrayIconService(fixture.Context, backend, () => DarkTaskbar);
        backend.Operations.Clear();

        fixture.Store.NotifyChanged();
        fixture.Store.IsRefreshing = true;
        fixture.Store.IsRefreshing = false;
        Assert.Empty(backend.Operations);

        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loaded(UsageSamples.Claude(fiveHour: 41));
        Assert.Equal(["tooltip", "show Claude 41"], backend.Operations);
    });

    [Fact]
    public void IconsComeAndGoWithTheirProviders() => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture();
        var backend = new RecordingTrayIconBackend();
        using var service = new TrayIconService(fixture.Context, backend, () => DarkTaskbar);
        backend.Operations.Clear();

        fixture.Settings.GeminiVisible = true;
        Assert.Equal(["tooltip", "show Gemini 24"], backend.Operations);

        backend.Operations.Clear();
        fixture.Settings.ClaudeVisible = false;
        Assert.Equal(["tooltip", "hide Claude"], backend.Operations);

        backend.Operations.Clear();
        fixture.Settings.ClaudeVisible = true;
        Assert.Equal(["tooltip", "show Claude 37"], backend.Operations);
    });

    [Fact]
    public void ANewTaskbarLookRedrawsEveryIcon() => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture();
        var backend = new RecordingTrayIconBackend();
        var taskbar = DarkTaskbar;
        using var service = new TrayIconService(fixture.Context, backend, () => taskbar);
        backend.Operations.Clear();

        taskbar = new TaskbarAppearance(IsLight: true, ContrastColor: null, 24);
        service.UpdateIcons();

        Assert.Equal(["show Claude 37", "show Codex 12"], backend.Operations);
        Assert.Equal(taskbar, backend.Appearance);
    });

    [Fact]
    public void LongTooltipsAreCutToWhatWindowsAccepts()
    {
        var backend = new RecordingTrayIconBackend();
        using var controller = new TrayIconController(backend, new RecordingAppActions());
        var text = new string('x', 150);

        controller.Show(new TrayLabel([], text), DarkTaskbar);

        Assert.Equal(text[..127], backend.Tooltip);
        using var icon = new Forms.NotifyIcon();
        icon.Text = backend.Tooltip;
    }

    [Fact]
    public void AClosedTrayDoesNothingAnymore() => WpfTestHost.Run(() =>
    {
        using var fixture = Fixture();
        var backend = new RecordingTrayIconBackend();
        var service = new TrayIconService(fixture.Context, backend, () => DarkTaskbar);
        backend.Operations.Clear();

        service.Dispose();
        service.Dispose();
        backend.RaiseClick();
        backend.RaiseCommand(TrayMenuCommand.Quit);
        fixture.Store.Claude = ProviderState<ClaudeAccountSnapshot>.Loading;
        fixture.Settings.Language = AppLanguage.Korean;
        service.UpdateIcons();

        Assert.Equal(["dispose"], backend.Operations);
        Assert.Empty(fixture.Actions.Calls);
    });

    [Fact]
    public void TheWindowsMenuIsBuiltOnceAndRunsItsCommands() => WpfTestHost.Run(() =>
    {
        using var backend = new WinFormsTrayIconBackend();
        var invoked = new List<TrayMenuCommand>();
        backend.CommandInvoked += (_, command) => invoked.Add(command);
        backend.SetMenu(TrayMenu.For(new AppSettings { Language = AppLanguage.English }));
        var before = backend.Menu.Items.Cast<Forms.ToolStripItem>().ToArray();

        backend.SetMenu(TrayMenu.For(new AppSettings { Language = AppLanguage.Korean, StartWithWindows = true }));
        foreach (var item in before)
        {
            item.PerformClick();
        }

        Assert.Equal(before, backend.Menu.Items.Cast<Forms.ToolStripItem>());
        Assert.Equal([3, 8], before.Index().Where(item => item.Item is Forms.ToolStripSeparator).Select(item => item.Index));
        Assert.Equal("설정", before[7].Text);
        Assert.True(((Forms.ToolStripMenuItem)before[6]).Checked);
        Assert.Equal(Enum.GetValues<TrayMenuCommand>(), invoked);
    });

    [Fact]
    public void TheTaskbarOfThisComputerCanBeRead()
    {
        var appearance = TaskbarAppearance.Read();

        Assert.InRange(appearance.IconSize, 16, 128);
        Assert.Equal(Forms.SystemInformation.HighContrast, appearance.ContrastColor is not null);
    }

    /// <summary>Shows a real icon for a moment and loses it like after a restart of the taskbar.</summary>
    [OptInFact("CLAUDEUSAGE_LIVE_TRAY_TEST")]
    public void IconsReturnAfterTheTaskbarRestarted() => WpfTestHost.Run(() =>
    {
        using var backend = new WinFormsTrayIconBackend();
        backend.SetTooltip("Claude 38%");
        backend.ShowIcon(
            new TrayIconContent(UsageProvider.Claude, "38", TrayTextTone.Normal, TrayTextWeight.SemiBold),
            DarkTaskbar);
        var identity = IdentityOf(backend.IconOf(UsageProvider.Claude));
        Assert.True(IsInTray(identity));

        var data = new NotifyIconData { Size = Marshal.SizeOf<NotifyIconData>(), Window = identity.Window, Id = identity.Id };
        Assert.True(ShellNotifyIcon(DeleteIcon, ref data));
        Assert.False(IsInTray(identity));

        _ = SendMessage(identity.Window, RegisterWindowMessage("TaskbarCreated"), 0, 0);
        Assert.True(IsInTray(identity));
    });

    private const uint DeleteIcon = 2;

    private static SurfaceFixture Fixture() => new(new AppSettings { Language = AppLanguage.English });

    /// <summary>Windows Forms has no public way to ask how the shell knows an icon.</summary>
    private static (nint Window, uint Id) IdentityOf(Forms.NotifyIcon icon)
    {
        object? Field(string name) => typeof(Forms.NotifyIcon)
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?
            .GetValue(icon);
        var window = Assert.IsType<Forms.NativeWindow>(Field("_window"), exactMatch: false);
        return (window.Handle, Convert.ToUInt32(Field("_id"), CultureInfo.InvariantCulture));
    }

    private static bool IsInTray((nint Window, uint Id) identity)
    {
        var identifier = new NotifyIconIdentifier
        {
            Size = Marshal.SizeOf<NotifyIconIdentifier>(),
            Window = identity.Window,
            Id = identity.Id,
        };
        return ShellNotifyIconGetRect(ref identifier, out _) == 0;
    }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconGetRect")]
    private static extern int ShellNotifyIconGetRect(ref NotifyIconIdentifier identifier, out Edges place);

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData data);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wordParameter, nint longParameter);

    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [StructLayout(LayoutKind.Sequential)]
    private struct NotifyIconIdentifier
    {
        public int Size;
        public nint Window;
        public uint Id;
        public Guid Item;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Edges
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    /// <summary>The start of the Windows structure; the rest is only padding for its size.</summary>
    [StructLayout(LayoutKind.Sequential, Size = 976)]
    private struct NotifyIconData
    {
        public int Size;
        public nint Window;
        public uint Id;
    }

    private sealed class RecordingTrayIconBackend : ITrayIconBackend
    {
        public event EventHandler? Clicked;

        public event EventHandler<TrayMenuCommand>? CommandInvoked;

        public List<string> Operations { get; } = [];

        public string Tooltip { get; private set; } = string.Empty;

        public IReadOnlyList<TrayMenuEntry> Menu { get; private set; } = [];

        public TaskbarAppearance? Appearance { get; private set; }

        public void ShowIcon(TrayIconContent content, TaskbarAppearance appearance)
        {
            Appearance = appearance;
            Operations.Add($"show {content.Provider} {content.Text}");
        }

        public void HideIcon(UsageProvider provider) => Operations.Add($"hide {provider}");

        public void SetTooltip(string text)
        {
            Tooltip = text;
            Operations.Add("tooltip");
        }

        public void SetMenu(IReadOnlyList<TrayMenuEntry> entries)
        {
            Menu = entries;
            Operations.Add("menu");
        }

        public void Dispose() => Operations.Add("dispose");

        public void RaiseClick() => Clicked?.Invoke(this, EventArgs.Empty);

        public void RaiseCommand(TrayMenuCommand command) => CommandInvoked?.Invoke(this, command);
    }
}

using System.IO;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Tests;

public sealed class CodexExecutableLocatorTests : IDisposable
{
    private const long CommandLineToolBytes = 2 * 1024 * 1024;
    private const long LauncherBytes = 19_760;

    private readonly string _root =
        Path.Combine(Path.GetTempPath(), $"claudeusage-locator-{Guid.NewGuid():N}");

    private readonly AppSettings _settings = new();
    private CodexSearchLocations _locations;
    private int _packageLookups;

    public CodexExecutableLocatorTests()
    {
        _locations = new CodexSearchLocations(
            At("local"),
            At("roaming"),
            At("home"),
            At("programs"),
            SearchPath: null,
            IsArm64: false,
            () =>
            {
                _packageLookups++;
                return Directory.Exists(Package) ? Package : null;
            });
        Directory.CreateDirectory(_root);
    }

    private string Package => At("programs", "WindowsApps", "OpenAI.Codex_1.0_x64__test");

    private string PackagedTool => Path.Combine(Package, "app", "resources", "codex.exe");

    private string CachedTool => At("local", "OpenAI", "Codex", "bin", "abc", "codex.exe");

    private string NpmTool => At(
        "roaming", "npm", "node_modules", "@openai", "codex", "node_modules", "@openai", "codex-win32-x64",
        "vendor", "x86_64-pc-windows-msvc", "bin", "codex.exe");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void EachKnownPlaceIsFoundOnItsOwn()
    {
        _locations = _locations with { SearchPath = $"relative;;\"{At("tools")}\"" };
        string[] places =
        [
            PackagedTool,
            CachedTool,
            At("local", "Programs", "OpenAI", "Codex", "resources", "codex.exe"),
            At("home", ".local", "bin", "codex.exe"),
            At("tools", "codex.exe"),
            NpmTool,
        ];

        foreach (var place in places)
        {
            Write(place);

            Assert.Equal([place], Locator().FindCandidates());
            Assert.Equal(place, Locator().Resolve());
            Assert.True(Locator().HasCandidate);

            File.Delete(place);
        }
    }

    [Fact]
    public void WithoutAnyPlaceThereIsNoCandidate()
    {
        Assert.Empty(Locator().FindCandidates());
        Assert.Null(Locator().Resolve());
        Assert.False(Locator().HasCandidate);
    }

    [Fact]
    public void DesktopCopiesComeBeforeSeparateInstallations()
    {
        var onPath = At("tools", "codex.exe");
        _locations = _locations with { SearchPath = $"{At("tools")};{At("tools")}" };
        foreach (var place in (string[])[NpmTool, onPath, At("home", ".local", "bin", "codex.exe"), CachedTool, PackagedTool])
        {
            Write(place);
        }

        Assert.Equal(
            [PackagedTool, CachedTool, At("home", ".local", "bin", "codex.exe"), onPath, NpmTool],
            Locator().FindCandidates());
    }

    [Fact]
    public void TheSameLocatorNoticesAMovedExecutable()
    {
        var locator = Locator();
        Write(CachedTool);
        Assert.Equal(CachedTool, locator.Resolve());

        File.Delete(CachedTool);
        Write(PackagedTool);
        Assert.Equal(PackagedTool, locator.Resolve());

        File.Delete(PackagedTool);
        Assert.Null(locator.Resolve());
    }

    [Fact]
    public void TheProgramThatOpensTheDesktopAppIsNeverReturned()
    {
        var launcher = Path.Combine(Package, "app", "Codex.exe");
        var stub = At("local", "Programs", "OpenAI", "Codex", "Codex.exe");
        var desktop = At("desktop", "Codex.exe");
        Write(launcher, LauncherBytes);
        Write(stub, LauncherBytes);
        Write(desktop);
        Write(At("desktop", "resources", "app.asar"), 1);
        _locations = _locations with { SearchPath = At("desktop") };
        _settings.CodexExecutablePath = desktop;

        Assert.Empty(Locator().FindCandidates());
        Assert.False(Locator().HasCandidate);
    }

    [Fact]
    public void AnExecutableChosenInTheSettingsIsTheOnlyCandidate()
    {
        Write(PackagedTool);
        Write(CachedTool);
        var chosen = At("mine", "codex.exe");
        Write(chosen, bytes: 10);
        _settings.CodexExecutablePath = chosen;

        Assert.Equal([chosen], Locator().FindCandidates());
    }

    [Theory]
    [InlineData("missing.exe")]
    [InlineData("other.exe")]
    [InlineData("codex.exe")]
    public void AnUnusableChoiceFallsBackToTheSearch(string name)
    {
        Write(CachedTool);
        Write(At("mine", "other.exe"));
        Write(At("mine", "codex.exe"), bytes: 0);
        _settings.CodexExecutablePath = At("mine", name);

        Assert.Equal([CachedTool], Locator().FindCandidates());
    }

    [Fact]
    public void AStoredPathIntoAPackageIsReplacedByTheCurrentPackage()
    {
        Write(PackagedTool);
        var old = At("programs", "WindowsApps", "OpenAI.Codex_0.9_x64__test", "app", "resources", "codex.exe");
        Write(old);
        _settings.CodexExecutablePath = old;

        Assert.Equal([PackagedTool], Locator().FindCandidates());
    }

    [Fact]
    public void TheNewestCachedCopyWins()
    {
        var older = At("local", "OpenAI", "Codex", "bin", "aaa", "codex.exe");
        var newer = At("local", "OpenAI", "Codex", "bin", "zzz", "codex.exe");
        Write(older);
        Write(newer);
        File.SetLastWriteTimeUtc(older, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(newer, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal([newer, older], Locator().FindCandidates());
    }

    [Fact]
    public void ArmComputersUseTheirOwnNpmPackage()
    {
        Write(NpmTool);
        var arm = NpmTool
            .Replace("win32-x64", "win32-arm64", StringComparison.Ordinal)
            .Replace("x86_64", "aarch64", StringComparison.Ordinal);
        Write(arm);
        _locations = _locations with { IsArm64 = true };

        Assert.Equal([arm], Locator().FindCandidates());
    }

    [Fact]
    public void AvailabilityAsksForThePackageOnlyWhenNothingElseIsThere()
    {
        Write(CachedTool);
        Assert.True(Locator().HasCandidate);
        Assert.Equal(0, _packageLookups);

        File.Delete(CachedTool);
        Write(PackagedTool);
        Assert.True(Locator().HasCandidate);
        Assert.Equal(1, _packageLookups);
    }

    private CodexExecutableLocator Locator() => new(_settings, () => _locations);

    private string At(params string[] parts) => Path.Combine([_root, .. parts]);

    private static void Write(string path, long bytes = CommandLineToolBytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var file = File.Create(path);
        file.SetLength(bytes);
    }
}

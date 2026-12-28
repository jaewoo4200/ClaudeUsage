using System.IO;
using System.Windows.Media;
using ClaudeUsage.Core.CodexPet;
using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Keeps the pet that is selected in the Codex app ready to draw, ported from the macOS
/// <c>CodexPetStore</c>. Create one for the whole app and use it on the UI thread; files are read
/// and decoded in the background.
/// </summary>
public sealed class CodexPetStore : ICodexPetSource
{
    /// <summary>Several surfaces may ask at the same time; the files are read once.</summary>
    private static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(4);

    private readonly CodexPetReader _reader;
    private readonly TimeProvider _time;
    private readonly Dictionary<CodexPetPose, ImageSource> _frames = [];
    private CodexPetSheet? _sheet;
    private string? _revision;
    private long? _lastStarted;
    private bool _isRefreshing;

    public CodexPetStore()
        : this(new CodexPetReader(CodexPetReader.DefaultHome(), InstalledArchives()), TimeProvider.System)
    {
    }

    internal CodexPetStore(CodexPetReader reader, TimeProvider time)
    {
        _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    public event EventHandler? Changed;

    public string? PetName => _sheet?.Name;

    public ImageSource? Frame(PetMood mood, TimeSpan time)
    {
        if (_sheet is not { } sheet)
        {
            return null;
        }

        var pose = CodexPetSheetRules.Pose(mood, time);
        if (!_frames.TryGetValue(pose, out var frame))
        {
            frame = sheet.Cell(pose);
            _frames[pose] = frame;
        }

        return frame;
    }

    public async Task RefreshAsync()
    {
        if (_isRefreshing
            || (_lastStarted is { } last && _time.GetElapsedTime(last) < MinimumInterval))
        {
            return;
        }

        _isRefreshing = true;
        _lastStarted = _time.GetTimestamp();
        try
        {
            var known = _revision;
            var source = await Task.Run(_reader.Find);
            if (source?.Revision == known)
            {
                return;
            }

            // A sheet that cannot be decoded is not tried again until the pet changes.
            Show(source?.Revision, source is null ? null : await Task.Run(() => CodexPetSheet.DecodeAsync(source)));
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    private void Show(string? revision, CodexPetSheet? sheet)
    {
        var isVisibleChange = sheet is not null || _sheet is not null;
        _frames.Clear();
        _revision = revision;
        _sheet = sheet;
        if (isVisibleChange)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// The archives of the desktop app. The newer layout keeps the pets in <c>webview.asar</c>.
    /// The install folder contains the version, so it is looked up again once it disappears.
    /// </summary>
    private static Func<IReadOnlyList<string>> InstalledArchives()
    {
        string? package = null;
        return () =>
        {
            if (package is null || !Directory.Exists(package))
            {
                package = CodexDesktopPackage.FindInstallPath();
            }

            return package is null ? [] : ArchivesIn(package);
        };
    }

    internal static IReadOnlyList<string> ArchivesIn(string package) =>
    [
        Path.Combine(package, "app", "resources", "webview.asar"),
        Path.Combine(package, "app", "resources", "app.asar"),
    ];
}

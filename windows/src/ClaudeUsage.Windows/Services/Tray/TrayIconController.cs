using ClaudeUsage.Core.Models;

namespace ClaudeUsage.Windows.Services.Tray;

/// <summary>The part of the tray that talks to Windows.</summary>
internal interface ITrayIconBackend : IDisposable
{
    /// <summary>The left button was released on an icon.</summary>
    event EventHandler? Clicked;

    event EventHandler<TrayMenuCommand>? CommandInvoked;

    /// <summary>Shows the icon of a provider, or changes it in place.</summary>
    void ShowIcon(TrayIconContent content, TaskbarAppearance appearance);

    void HideIcon(UsageProvider provider);

    void SetTooltip(string text);

    void SetMenu(IReadOnlyList<TrayMenuEntry> entries);
}

/// <summary>
/// Keeps the tray icons equal to the label. It passes only real changes on, so an icon is not drawn
/// again for a reading that looks the same.
/// </summary>
internal sealed class TrayIconController : IDisposable
{
    /// <summary>Windows cuts longer texts off, and the icon class refuses them.</summary>
    internal const int MaximumTooltipLength = 127;

    private readonly ITrayIconBackend _backend;
    private readonly IAppActions _actions;
    private readonly Dictionary<UsageProvider, TrayIconContent> _shown = [];
    private TaskbarAppearance? _appearance;
    private string? _tooltip;
    private IReadOnlyList<TrayMenuEntry> _menu = [];
    private bool _isDisposed;

    public TrayIconController(ITrayIconBackend backend, IAppActions actions)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _actions = actions ?? throw new ArgumentNullException(nameof(actions));
        _backend.Clicked += OnClicked;
        _backend.CommandInvoked += OnCommandInvoked;
    }

    public void Show(TrayLabel label, TaskbarAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(appearance);
        if (_isDisposed)
        {
            return;
        }

        // The tooltip first, so that a new icon already has its name.
        ShowTooltip(label.Tooltip);
        var isRestyled = appearance != _appearance;
        _appearance = appearance;
        foreach (var icon in label.Icons.Where(icon => isRestyled || _shown.GetValueOrDefault(icon.Provider) != icon))
        {
            _shown[icon.Provider] = icon;
            _backend.ShowIcon(icon, appearance);
        }

        foreach (var provider in _shown.Keys.Except(label.Icons.Select(icon => icon.Provider)).ToArray())
        {
            _ = _shown.Remove(provider);
            _backend.HideIcon(provider);
        }
    }

    public void ShowMenu(IReadOnlyList<TrayMenuEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (_isDisposed || entries.SequenceEqual(_menu))
        {
            return;
        }

        _menu = entries;
        _backend.SetMenu(entries);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _backend.Clicked -= OnClicked;
        _backend.CommandInvoked -= OnCommandInvoked;
        _backend.Dispose();
    }

    private void ShowTooltip(string text)
    {
        var tooltip = text.Length <= MaximumTooltipLength ? text : text[..MaximumTooltipLength];
        if (tooltip != _tooltip)
        {
            _tooltip = tooltip;
            _backend.SetTooltip(tooltip);
        }
    }

    private void OnClicked(object? sender, EventArgs e) => _actions.ToggleFlyout();

    private void OnCommandInvoked(object? sender, TrayMenuCommand command) => TrayMenu.Run(command, _actions);
}

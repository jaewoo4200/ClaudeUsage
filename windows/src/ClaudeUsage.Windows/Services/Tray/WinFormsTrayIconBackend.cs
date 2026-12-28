using System.Drawing;
using ClaudeUsage.Core.Models;
using Forms = System.Windows.Forms;

namespace ClaudeUsage.Windows.Services.Tray;

/// <summary>
/// The notification area icons. All of them are created once and in a fixed order, because Windows
/// remembers by that order which ones the user wants to see. They come back by themselves when the
/// taskbar restarts.
/// </summary>
internal sealed class WinFormsTrayIconBackend : ITrayIconBackend
{
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly Dictionary<UsageProvider, Forms.NotifyIcon> _icons;
    private bool _isDisposed;

    public WinFormsTrayIconBackend()
    {
        _icons = Enum.GetValues<UsageProvider>().ToDictionary(provider => provider, _ => CreateIcon());
    }

    public event EventHandler? Clicked;

    public event EventHandler<TrayMenuCommand>? CommandInvoked;

    internal Forms.ContextMenuStrip Menu => _menu;

    internal Forms.NotifyIcon IconOf(UsageProvider provider) => _icons[provider];

    public void ShowIcon(TrayIconContent content, TaskbarAppearance appearance)
    {
        ArgumentNullException.ThrowIfNull(content);
        var target = _icons[content.Provider];
        var previous = target.Icon;
        target.Icon = TrayIconRenderer.Render(content, appearance);
        target.Visible = true;
        previous?.Dispose();
    }

    public void HideIcon(UsageProvider provider) => _icons[provider].Visible = false;

    public void SetTooltip(string text)
    {
        foreach (var icon in _icons.Values)
        {
            icon.Text = text;
        }
    }

    public void SetMenu(IReadOnlyList<TrayMenuEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var items = _menu.Items.OfType<Forms.ToolStripMenuItem>().ToArray();
        if (items.Length == 0)
        {
            items = [.. entries.Select(AddItem)];
        }

        foreach (var (entry, item) in entries.Zip(items))
        {
            item.Text = entry.Text;
            item.Checked = entry.IsChecked;
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        foreach (var icon in _icons.Values)
        {
            var image = icon.Icon;
            icon.Visible = false;
            icon.Dispose();
            image?.Dispose();
        }

        _menu.Dispose();
    }

    private Forms.NotifyIcon CreateIcon()
    {
        var icon = new Forms.NotifyIcon { ContextMenuStrip = _menu };
        icon.MouseUp += OnMouseUp;
        return icon;
    }

    private Forms.ToolStripMenuItem AddItem(TrayMenuEntry entry)
    {
        if (entry.StartsGroup)
        {
            _ = _menu.Items.Add(new Forms.ToolStripSeparator());
        }

        var command = entry.Command;
        var item = new Forms.ToolStripMenuItem(entry.Text, null, (_, _) => CommandInvoked?.Invoke(this, command));
        _ = _menu.Items.Add(item);
        return item;
    }

    private void OnMouseUp(object? sender, Forms.MouseEventArgs e)
    {
        if (e.Button == Forms.MouseButtons.Left)
        {
            Clicked?.Invoke(this, EventArgs.Empty);
        }
    }
}

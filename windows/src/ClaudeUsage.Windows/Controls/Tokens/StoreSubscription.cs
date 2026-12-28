using System.Windows;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Tokens;

/// <summary>
/// Keeps a control in step with a <see cref="UsageStore"/> while the control is on screen. The
/// store outlives every window, so the control must not stay subscribed after it is unloaded.
/// </summary>
internal sealed class StoreSubscription
{
    private readonly FrameworkElement _owner;
    private readonly Action _refresh;
    private UsageStore? _store;
    private bool _isListening;

    public StoreSubscription(FrameworkElement owner, Action refresh)
    {
        _owner = owner;
        _refresh = refresh;
        owner.Loaded += (_, _) =>
        {
            Listen();
            _refresh();
        };
        owner.Unloaded += (_, _) => StopListening();
    }

    public void Use(UsageStore? store)
    {
        StopListening();
        _store = store;
        if (_owner.IsLoaded)
        {
            Listen();
        }

        _refresh();
    }

    private void Listen()
    {
        if (_isListening || _store is null)
        {
            return;
        }

        _store.Changed += OnStoreChanged;
        _isListening = true;
    }

    private void StopListening()
    {
        if (!_isListening || _store is null)
        {
            return;
        }

        _store.Changed -= OnStoreChanged;
        _isListening = false;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => _refresh();
}

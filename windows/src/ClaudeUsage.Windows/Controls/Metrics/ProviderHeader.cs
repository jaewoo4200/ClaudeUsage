using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls.Gauges;
using ClaudeUsage.Windows.Design;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;

namespace ClaudeUsage.Windows.Controls.Metrics;

/// <summary>
/// Icon, name, connection state and plan of one provider, in the header style of the app's theme.
/// It follows the store, the theme and the language by itself.
/// </summary>
public sealed class ProviderHeader : Decorator, IDisposable
{
    private readonly UsageStore _store;
    private readonly UsageProvider _provider;
    private readonly MetricDensity _density;
    private UIElement? _statusAccessory;
    private HeaderLayout? _layout;
    private bool _isDisposed;

    /// <param name="density">Regular for the flyout, compact for the widgets.</param>
    public ProviderHeader(UsageStore store, UsageProvider provider, MetricDensity density)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _provider = provider;
        _density = density;
        DesignScope.FollowAppTheme(this);
        Rebuild();
        _store.Changed += OnStoreChanged;
        _store.Settings.PropertyChanged += OnSettingChanged;
    }

    /// <summary>
    /// A small control after the name, such as the Gemini status button of the widgets. In the
    /// gauge themes it takes the place of the connection dot.
    /// </summary>
    public UIElement? StatusAccessory
    {
        get => _statusAccessory;
        set
        {
            _layout?.Release();
            _statusAccessory = value;
            Rebuild();
        }
    }

    internal ProviderHeaderState State { get; private set; } = new(string.Empty, string.Empty, false, null);

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _store.Changed -= OnStoreChanged;
        _store.Settings.PropertyChanged -= OnSettingChanged;
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == DesignScope.TokensProperty && _layout is not null)
        {
            Rebuild();
        }
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Update();

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.Language))
        {
            Update();
        }
    }

    private void Rebuild()
    {
        _layout?.Release();
        var tokens = DesignScope.GetTokens(this);
        var isCompact = _density == MetricDensity.Compact;
        _layout = tokens.IsLegacy
            ? new LegacyHeaderLayout(tokens, _provider, isCompact, _statusAccessory)
            : new GaugeHeaderLayout(tokens, _provider, isCompact, _statusAccessory);
        Child = _layout.Root;
        Update();
    }

    private void Update()
    {
        State = ProviderHeaderState.From(_store, _provider, _density);
        _layout?.Update(State);
    }
}

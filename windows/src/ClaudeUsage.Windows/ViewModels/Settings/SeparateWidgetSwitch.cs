using System.ComponentModel;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>Whether one service has its own widget window in the "Split" layout.</summary>
public sealed class SeparateWidgetSwitch : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs EveryProperty = new(string.Empty);

    private readonly UsageProvider _provider;
    private readonly AppSettings _settings;

    internal SeparateWidgetSwitch(UsageProvider provider, WidgetSettingsModel card)
    {
        _provider = provider;
        _settings = card.Settings;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ProviderBrand Brand => ProviderIcon.BrandOf(_provider);

    public string Title => _provider switch
    {
        UsageProvider.Claude => L10n.T("show_claude_widget", _settings.Language),
        UsageProvider.Codex => L10n.T("show_openai_widget", _settings.Language),
        _ => _provider.ToString(),
    };

    public bool IsVisible => _settings.IsProviderVisible(_provider);

    /// <summary>False for the last widget that would be shown, so that one always stays.</summary>
    public bool CanChange => !IsOn || _settings.VisibleProviders.Any(other =>
        other != _provider && _settings.IsSeparateWidgetEnabled(other));

    public bool IsOn
    {
        get => _settings.IsSeparateWidgetEnabled(_provider);
        set
        {
            if (value || CanChange)
            {
                Store(value);
            }

            NotifyChanged();
        }
    }

    internal void NotifyChanged() => PropertyChanged?.Invoke(this, EveryProperty);

    private void Store(bool value)
    {
        switch (_provider)
        {
            case UsageProvider.Claude:
                _settings.SeparateClaudeWidgetEnabled = value;
                break;
            case UsageProvider.Codex:
                _settings.SeparateCodexWidgetEnabled = value;
                break;
            case UsageProvider.Gemini:
                _settings.SeparateGeminiWidgetEnabled = value;
                break;
            default:
                throw new InvalidOperationException($"No separate widget for {_provider}.");
        }
    }
}

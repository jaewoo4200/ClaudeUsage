using System.ComponentModel;
using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>The "Services" section: which providers the app fetches and shows.</summary>
public sealed class ServiceSettingsModel(AppSettings settings) : SettingsCardModel(settings)
{
    public IReadOnlyList<ServiceSwitch> Services { get; } =
        [.. Enum.GetValues<UsageProvider>().Select(provider => new ServiceSwitch(provider, settings))];

    protected override void OnChanged()
    {
        foreach (var service in Services)
        {
            service.NotifyChanged();
        }

        base.OnChanged();
    }
}

/// <summary>One service. The last visible one is locked, because one always has to stay on.</summary>
public sealed class ServiceSwitch : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs EveryProperty = new(string.Empty);

    private readonly UsageProvider _provider;
    private readonly AppSettings _settings;

    internal ServiceSwitch(UsageProvider provider, AppSettings settings)
    {
        _provider = provider;
        _settings = settings;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ProviderBrand Brand => ProviderIcon.BrandOf(_provider);

    /// <summary>A product name, the same in every language.</summary>
    public string Title => _provider.ToString();

    public bool IsLocked => _settings.OnlyVisibleProvider == _provider;

    /// <summary>Why a locked service cannot be switched off. Null leaves the tooltip out.</summary>
    public string? LockedHelp => IsLocked ? L10n.T("services_last_one_help", _settings.Language) : null;

    /// <summary>What a screen reader says besides the name.</summary>
    public string StateText => L10n.T(IsOn ? "services_shown" : "provider_hidden", _settings.Language);

    public bool IsOn
    {
        get => _settings.IsProviderVisible(_provider);
        set
        {
            _settings.SetProviderVisible(_provider, value);

            // The control has to go back when the change was refused.
            NotifyChanged();
        }
    }

    internal void NotifyChanged() => PropertyChanged?.Invoke(this, EveryProperty);
}

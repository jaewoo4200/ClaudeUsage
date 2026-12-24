using ClaudeUsage.Core.Models;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.ViewModels.Settings;

/// <summary>The Claude and Codex rows of the "Account" section. Gemini brings its own row.</summary>
public sealed class AccountSettingsModel : SettingsCardModel
{
    private readonly UsageStore _store;

    public AccountSettingsModel(SurfaceContext context)
        : base((context ?? throw new ArgumentNullException(nameof(context))).Settings)
    {
        _store = context.Store;
        Actions = context.Actions;
        _store.Changed += OnStoreChanged;
    }

    public IAppActions Actions { get; }

    public string ClaudeName =>
        _store.Claude.Usage?.Organization.Name is { Length: > 0 } name ? name : "Claude";

    public bool IsClaudeHidden => !Settings.ClaudeVisible;

    public bool IsClaudeConnected => _store.Claude.IsLoaded;

    public bool NeedsClaudeSignIn => !IsClaudeConnected;

    public string? ClaudePlan => PlanTextOf(_store, UsageProvider.Claude);

    public bool IsCodexHidden => !Settings.CodexVisible;

    public string? CodexPlan => PlanTextOf(_store, UsageProvider.Codex);

    /// <summary>Takes the place of the plan while Codex is not connected. Empty otherwise.</summary>
    public string CodexStatus => _store.Codex.Status switch
    {
        ProviderStatus.Loaded => string.Empty,
        ProviderStatus.Loading => Text("loading"),
        ProviderStatus.Error => _store.ErrorTextOf(UsageProvider.Codex) ?? Text("load_failed"),
        _ => Text("openai_not_connected"),
    };

    /// <summary>Hybrid and Aura write the short upper-case name on their dark badge.</summary>
    internal static string? PlanTextOf(UsageStore store, UsageProvider provider) =>
        store.Settings.Theme is ThemeKind.Hybrid or ThemeKind.Aura
            ? store.PlanCompactName(provider)
            : store.PlanDisplayName(provider);

    protected override void Unsubscribe() => _store.Changed -= OnStoreChanged;

    private void OnStoreChanged(object? sender, EventArgs e) => OnChanged();
}

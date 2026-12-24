using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls;
using ClaudeUsage.Windows.Services;

namespace ClaudeUsage.Windows.Views.Flyout;

/// <summary>
/// The scrolling part of the flyout: the companion and one section per visible provider. A
/// section is created when its provider is switched on and disposed when it is switched off.
/// </summary>
internal sealed class FlyoutSections : StackPanel, IDisposable
{
    private const double SectionSpacing = 16;

    /// <summary>The companion comes first and stays in place when it is hidden.</summary>
    private const int FirstSection = 1;

    private readonly SurfaceContext _context;
    private bool _isDisposed;

    public FlyoutSections(SurfaceContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        Children.Add(new CompanionPanel
        {
            ViewModel = context.Companion,
            Layout = CompanionPresentationMode.Summary,
            Margin = new Thickness(0, 0, 0, SectionSpacing),
        });
        Update();
        context.Store.Changed += OnStoreChanged;
    }

    internal IReadOnlyList<ProviderSection> Sections => [.. Children.OfType<ProviderSection>()];

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _context.Store.Changed -= OnStoreChanged;
        foreach (var section in Sections)
        {
            section.Dispose();
        }
    }

    // The visible providers are part of the store's change event.
    private void OnStoreChanged(object? sender, EventArgs e) => Update();

    private void Update()
    {
        var wanted = _context.Settings.VisibleProviders;
        var current = Sections;
        if (current.Select(section => section.Provider).SequenceEqual(wanted))
        {
            return;
        }

        foreach (var section in current.Where(section => !wanted.Contains(section.Provider)))
        {
            Children.Remove(section);
            section.Dispose();
        }

        for (var index = 0; index < wanted.Count; index++)
        {
            var provider = wanted[index];
            var section = current.FirstOrDefault(candidate => candidate.Provider == provider);
            if (section is null)
            {
                section = new ProviderSection(_context, provider);
                Children.Insert(FirstSection + index, section);
            }

            section.HasDivider = index > 0;
            section.Margin = new Thickness(0, index > 0 ? SectionSpacing : 0, 0, 0);
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.ViewModels;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Controls;

/// <summary>
/// Says why Gemini has no current reading and offers to connect it. It takes no space while the
/// reading is current, and follows the store by itself.
/// </summary>
public partial class GeminiConnectionStatus : UserControl
{
    private const double RegularSize = 12;
    private const double RegularSmallSize = 11;
    private const double CompactSize = 11;
    private const double CompactSmallSize = 10;

    private readonly GeminiStatusContext _context;
    private readonly Action? _beforeConnect;
    private GeminiStatusContent? _shown;

    /// <param name="context">The readings and actions of the app.</param>
    /// <param name="isCompact">Smaller text, for the widgets.</param>
    /// <param name="beforeConnect">Runs before the connection window opens, for example to close a popup.</param>
    public GeminiConnectionStatus(
        GeminiStatusContext context,
        bool isCompact = false,
        Action? beforeConnect = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _beforeConnect = beforeConnect;
        InitializeComponent();
        HeadlineText.FontSize = isCompact ? CompactSize : RegularSize;
        ErrorText.FontSize = HeadlineText.FontSize;
        ConnectText.FontSize = HeadlineText.FontSize;
        UpdatedText.FontSize = isCompact ? CompactSmallSize : RegularSmallSize;
        DetailText.FontSize = UpdatedText.FontSize;

        // The store outlives this view, so it must not keep it alive.
        WeakEventManager<UsageStore, EventArgs>.AddHandler(
            context.Store, nameof(UsageStore.Changed), OnStoreChanged);
        Refresh();
    }

    private void OnStoreChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var content = GeminiStatusContent.From(_context.Store);
        if (content == _shown)
        {
            return;
        }

        _shown = content;
        SetVisible(this, content != GeminiStatusContent.Empty);
        SetVisible(BusySpinner, content.IsBusy);
        SetVisible(HeadlineRow, content.Headline is not null);
        SetVisible(ConnectButton, content.CanConnect);
        HeadlineGlyph.Kind = content.Glyph ?? ConnectionGlyphKind.Sync;
        HeadlineRow.ToolTip = content.HeadlineHelp;
        WholeWordText.SetText(HeadlineText, content.Headline);
        ShowOptional(UpdatedText, content.Updated);
        ShowOptional(DetailText, content.Detail);
        ShowOptional(ErrorText, content.Error);
    }

    private void OnConnect(object sender, RoutedEventArgs e)
    {
        _beforeConnect?.Invoke();
        _context.Actions.OpenGeminiConnection();
    }

    private static void ShowOptional(TextBlock block, string? text)
    {
        WholeWordText.SetText(block, text);
        SetVisible(block, !string.IsNullOrEmpty(text));
    }

    private static void SetVisible(UIElement element, bool isVisible) =>
        element.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
}

using System.Windows;
using System.Windows.Controls;
using ClaudeUsage.Windows.Controls.Tokens;
using ClaudeUsage.Windows.Services;
using ClaudeUsage.Windows.ViewModels;
using UserControl = System.Windows.Controls.UserControl;

namespace ClaudeUsage.Windows.Controls;

/// <summary>Everything about the Gemini connection, 280 wide, for the popup of the widget button.</summary>
public partial class GeminiConnectionDetails : UserControl
{
    private const int StatusPosition = 3;
    private static readonly Thickness StatusMargin = new(0, 0, 0, 8);

    private readonly GeminiStatusContext _context;

    /// <param name="context">The readings and actions of the app.</param>
    /// <param name="beforeConnect">Runs before the connection window opens.</param>
    public GeminiConnectionDetails(GeminiStatusContext context, Action? beforeConnect = null)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        InitializeComponent();
        Lines.Children.Insert(
            StatusPosition,
            new GeminiConnectionStatus(context, beforeConnect: beforeConnect) { Margin = StatusMargin });
        WeakEventManager<UsageStore, EventArgs>.AddHandler(
            context.Store, nameof(UsageStore.Changed), OnChanged);
        WeakEventManager<IGeminiConnection, EventArgs>.AddHandler(
            context.Connection, nameof(IGeminiConnection.Changed), OnChanged);
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var store = _context.Store;
        Show(StateText, store.Gemini.IsLoaded ? store.GeminiStatusText : null);
        Show(UpdatedText, store.Gemini.IsLoaded ? store.GeminiUpdatedText : null);
        Show(AttemptText, _context.Connection.RecoveryAttemptSummary);
        Show(FailureText, _context.Connection.RefreshFailureSummary);
    }

    private static void Show(TextBlock block, string? text)
    {
        WholeWordText.SetText(block, text);
        block.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
    }
}

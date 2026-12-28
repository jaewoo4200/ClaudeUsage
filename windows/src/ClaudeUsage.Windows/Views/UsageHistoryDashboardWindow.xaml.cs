using ClaudeUsage.Windows.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ClaudeUsage.Windows.ViewModels;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClaudeUsage.Windows.Views;

public partial class UsageHistoryDashboardWindow : Window
{
    private readonly Action _clearHistory;

    /// <param name="viewModel">State of the window. The caller disposes it after the window closes.</param>
    /// <param name="clearHistory">Asks for confirmation, then deletes the history file.</param>
    public UsageHistoryDashboardWindow(
        UsageHistoryDashboardViewModel viewModel,
        Action clearHistory)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _clearHistory = clearHistory ?? throw new ArgumentNullException(nameof(clearHistory));
        InitializeComponent();
        WindowCaption.FollowAppTheme(this);
        ViewModel = viewModel;
        DataContext = viewModel;
    }

    public UsageHistoryDashboardViewModel ViewModel { get; }

    /// <summary>
    /// The place for today's cost card, between the divider and the note that it covers today only.
    /// The card stays in every scope. Bind the services it lists to
    /// <see cref="UsageHistoryDashboardViewModel.CostIncludesClaude"/> and
    /// <see cref="UsageHistoryDashboardViewModel.CostIncludesCodex"/>.
    /// </summary>
    public ContentControl CostSection => CostSectionHost;

    private void OnClearHistoryClick(object sender, RoutedEventArgs e) => _clearHistory();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }
}

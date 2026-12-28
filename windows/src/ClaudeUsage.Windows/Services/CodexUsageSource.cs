using ClaudeUsage.Core.Models;
using ClaudeUsage.Core.Parsing;

namespace ClaudeUsage.Windows.Services;

/// <summary>Reads Codex usage through whichever installed Codex executable answers.</summary>
public sealed class CodexUsageSource : ICodexUsageSource
{
    private readonly CodexExecutableLocator _locator;
    private readonly CodexAppServerClient _client;

    public CodexUsageSource(CodexExecutableLocator locator, CodexAppServerClient client)
    {
        _locator = locator ?? throw new ArgumentNullException(nameof(locator));
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <remarks>A folder on PATH that does not answer can hold this up: keep it off the UI thread.</remarks>
    public bool IsAvailable => _locator.HasCandidate;

    /// <remarks>
    /// Searching for and starting Codex can take a while, so none of it runs on the caller's thread.
    /// </remarks>
    public Task<OpenAIUsageData> FetchAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => FetchFromFirstWorkingAsync(cancellationToken), cancellationToken);

    /// <summary>
    /// Another executable is tried only when one cannot run at all. A slow or signed-out Codex is
    /// an answer: another copy would use the same account and take the same time.
    /// </summary>
    private async Task<OpenAIUsageData> FetchFromFirstWorkingAsync(CancellationToken cancellationToken)
    {
        CodexRpcException? failure = null;
        foreach (var executable in _locator.FindCandidates())
        {
            try
            {
                var payload = await _client.FetchAsync(executable, cancellationToken);
                return CodexUsageMapper.Parse(payload.RateLimits, payload.TokenUsage);
            }
            catch (CodexRpcException exception) when (
                exception.Kind is CodexRpcErrorKind.Unavailable or CodexRpcErrorKind.ProcessExited)
            {
                // An executable that started and then ended says more than one that never ran.
                failure = failure is null or { Kind: CodexRpcErrorKind.Unavailable } ? exception : failure;
            }
        }

        throw failure ?? new CodexRpcException(CodexRpcErrorKind.Unavailable, "Codex is not installed");
    }
}

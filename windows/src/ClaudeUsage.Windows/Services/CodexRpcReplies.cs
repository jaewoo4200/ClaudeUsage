using System.Text.Json;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// The answers a Codex app-server session waits for. Each line of its output is offered to
/// <see cref="Accept"/>; lines that are not replies are ignored.
/// </summary>
internal sealed class CodexRpcReplies
{
    public const int InitializeId = 0;
    public const int RateLimitsId = 7;
    public const int TokenUsageId = 8;

    private readonly TaskCompletionSource _initialized = NewSource();
    private readonly TaskCompletionSource<JsonElement> _rateLimits = NewSource<JsonElement>();
    private readonly TaskCompletionSource<JsonElement?> _tokenUsage = NewSource<JsonElement?>();

    /// <summary>
    /// Completes on any reply to the greeting, also an error. A real problem then shows up as the
    /// answer to the usage request, which says more.
    /// </summary>
    public Task Initialized => _initialized.Task;

    public Task<JsonElement> RateLimits => _rateLimits.Task;

    /// <summary>Null when Codex cannot tell the token usage. It is never an error.</summary>
    public Task<JsonElement?> TokenUsage => _tokenUsage.Task;

    /// <returns>The id of the reply, or null when the line is something else.</returns>
    public int? Accept(string line)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            var reply = document.RootElement;
            if (reply.ValueKind != JsonValueKind.Object
                || !reply.TryGetProperty("id", out var idElement)
                || idElement.ValueKind != JsonValueKind.Number
                || !idElement.TryGetInt32(out var id))
            {
                return null;
            }

            Accept(id, reply);
            return id;
        }
        catch (JsonException)
        {
            // Codex may print other text. The total timeout still applies.
            return null;
        }
    }

    /// <summary>Ends every wait that is still open.</summary>
    public void Fail(CodexRpcException exception)
    {
        _initialized.TrySetException(exception);
        _rateLimits.TrySetException(exception);
        _tokenUsage.TrySetResult(null);

        // Nobody waits for the later answers when an earlier step failed.
        _ = _initialized.Task.Exception;
        _ = _rateLimits.Task.Exception;
    }

    private void Accept(int id, JsonElement reply)
    {
        switch (id)
        {
            case InitializeId:
                _initialized.TrySetResult();
                break;
            case RateLimitsId when Failure(reply) is { } failure:
                _rateLimits.TrySetException(failure);
                break;
            case RateLimitsId:
                _rateLimits.TrySetResult(reply.GetProperty("result").Clone());
                break;
            case TokenUsageId:
                _tokenUsage.TrySetResult(HasError(reply) ? null : Result(reply)?.Clone());
                break;
        }
    }

    private static CodexRpcException? Failure(JsonElement reply)
    {
        if (!HasError(reply))
        {
            return Result(reply) is null ? Malformed() : null;
        }

        var error = reply.GetProperty("error");
        if (error.ValueKind != JsonValueKind.Object
            || !error.TryGetProperty("message", out var messageElement)
            || messageElement.ValueKind != JsonValueKind.String)
        {
            return Malformed();
        }

        var message = messageElement.GetString()!;
        var needsLogin = message.Contains("auth", StringComparison.OrdinalIgnoreCase)
            || message.Contains("login", StringComparison.OrdinalIgnoreCase);
        return new CodexRpcException(
            needsLogin ? CodexRpcErrorKind.AuthenticationRequired : CodexRpcErrorKind.Rejected,
            message);
    }

    private static CodexRpcException Malformed() =>
        new(CodexRpcErrorKind.Protocol, "Codex app-server sent an unknown answer");

    private static bool HasError(JsonElement reply) =>
        reply.TryGetProperty("error", out var error) && error.ValueKind != JsonValueKind.Null;

    private static JsonElement? Result(JsonElement reply) =>
        reply.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object
            ? result
            : null;

    private static TaskCompletionSource NewSource() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static TaskCompletionSource<T> NewSource<T>() =>
        new(TaskCreationOptions.RunContinuationsAsynchronously);
}

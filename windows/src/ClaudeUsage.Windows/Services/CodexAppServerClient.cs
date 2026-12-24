using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace ClaudeUsage.Windows.Services;

/// <summary>
/// Asks a Codex executable for the usage of the signed-in account over its line-based JSON
/// protocol. Every call starts a process and ends it again. Only read requests are sent.
/// </summary>
public sealed class CodexAppServerClient
{
    private const string InitializeRequest =
        """{"method":"initialize","id":0,"params":{"clientInfo":{"name":"claude_usage","title":"ClaudeUsage","version":"1.0"},"capabilities":{}}}""";

    private const string InitializedNotice = """{"method":"initialized","params":{}}""";
    private const string RateLimitsRequest = """{"method":"account/rateLimits/read","id":7}""";
    private const string TokenUsageRequest = """{"method":"account/usage/read","id":8}""";

    private static readonly TimeSpan DefaultTotalTimeout = TimeSpan.FromSeconds(20);

    // Codex never answers a request that starts with a byte order mark.
    private static readonly Encoding Utf8WithoutByteOrderMark = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly Action<string>? _diagnosticObserver;
    private readonly Func<string, ProcessStartInfo> _startInfoFactory;
    private readonly TimeSpan _totalTimeout;
    private readonly TimeSpan _optionalTokenGrace;

    public CodexAppServerClient(Action<string>? diagnosticObserver = null)
        : this(
            diagnosticObserver,
            CreateStartInfo,
            DefaultTotalTimeout,
            optionalTokenGrace: DefaultTotalTimeout)
    {
    }

    /// <param name="diagnosticObserver">Receives step names only, never content.</param>
    /// <param name="startInfoFactory">Turns an executable path into a process description.</param>
    /// <param name="totalTimeout">Limit for one call, counted from the start of the process.</param>
    /// <param name="optionalTokenGrace">
    /// How long the token usage may take after the usage limits arrived, within the total limit.
    /// </param>
    internal CodexAppServerClient(
        Action<string>? diagnosticObserver,
        Func<string, ProcessStartInfo> startInfoFactory,
        TimeSpan totalTimeout,
        TimeSpan optionalTokenGrace)
    {
        ArgumentNullException.ThrowIfNull(startInfoFactory);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(totalTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(optionalTokenGrace, TimeSpan.Zero);
        _diagnosticObserver = diagnosticObserver;
        _startInfoFactory = startInfoFactory;
        _totalTimeout = totalTimeout;
        _optionalTokenGrace = optionalTokenGrace;
    }

    /// <exception cref="CodexRpcException">The usage limits could not be read.</exception>
    public async Task<CodexRpcPayload> FetchAsync(string executablePath, CancellationToken cancellationToken)
    {
        using var process = new Process { StartInfo = _startInfoFactory(executablePath) };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_totalTimeout);
        Start(process);

        using var readerCancellation = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
        var replies = new CodexRpcReplies();
        var outputTask = ReadOutputAsync(process.StandardOutput, replies, readerCancellation.Token);
        var errorTask = DrainErrorAsync(process.StandardError, readerCancellation.Token);
        try
        {
            return await ExchangeAsync(process.StandardInput, replies, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new CodexRpcException(CodexRpcErrorKind.Timeout, "Codex app-server timed out");
        }
        catch (IOException exception)
        {
            throw new CodexRpcException(CodexRpcErrorKind.ProcessExited, "app-server closed", exception);
        }
        finally
        {
            readerCancellation.Cancel();
            Stop(process);
            await outputTask;
            await errorTask;
        }
    }

    internal static string ResolveWritableWorkingDirectory()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return !string.IsNullOrWhiteSpace(userProfile) && Directory.Exists(userProfile)
            ? userProfile
            : Path.GetTempPath();
    }

    internal static ProcessStartInfo CreateStartInfo(string executablePath)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            // Start-menu and StartupTask launches can inherit WindowsApps as
            // their current directory. Codex must receive a writable, stable CWD.
            WorkingDirectory = ResolveWritableWorkingDirectory(),
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardInputEncoding = Utf8WithoutByteOrderMark,
            StandardOutputEncoding = Utf8WithoutByteOrderMark,
            StandardErrorEncoding = Utf8WithoutByteOrderMark
        };
        startInfo.ArgumentList.Add("app-server");
        return startInfo;
    }

    private void Start(Process process)
    {
        try
        {
            if (!process.Start())
            {
                throw new CodexRpcException(CodexRpcErrorKind.Unavailable, "Codex could not be started");
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            throw new CodexRpcException(CodexRpcErrorKind.Unavailable, "Codex could not be started", exception);
        }

        _diagnosticObserver?.Invoke("process-started");
    }

    private async Task<CodexRpcPayload> ExchangeAsync(
        StreamWriter input,
        CodexRpcReplies replies,
        CancellationToken timeout)
    {
        await SendAsync(input, InitializeRequest, timeout);
        _diagnosticObserver?.Invoke("initialize-sent");
        await replies.Initialized.WaitAsync(timeout);
        _diagnosticObserver?.Invoke("initialize-completed");

        await SendAsync(input, InitializedNotice, timeout);
        await SendAsync(input, RateLimitsRequest, timeout);
        await SendAsync(input, TokenUsageRequest, timeout);
        var rateLimits = await replies.RateLimits.WaitAsync(timeout);

        // Token usage is supplementary: running out of time here keeps the limits. The delay ends
        // as cancelled when the total time is over, and WhenAny does not throw for that.
        await Task.WhenAny(replies.TokenUsage, Task.Delay(_optionalTokenGrace, timeout));
        var tokenUsage = replies.TokenUsage.IsCompleted ? await replies.TokenUsage : null;
        return new CodexRpcPayload(rateLimits, tokenUsage);
    }

    private static async Task SendAsync(
        StreamWriter writer,
        string message,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await writer.WriteLineAsync(message.AsMemory(), cancellationToken);
        await writer.FlushAsync(cancellationToken);
    }

    private async Task ReadOutputAsync(
        StreamReader reader,
        CodexRpcReplies replies,
        CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                _diagnosticObserver?.Invoke("stdout-line");
                if (replies.Accept(line) is { } id)
                {
                    _diagnosticObserver?.Invoke($"response:{id}");
                }
            }

            replies.Fail(new CodexRpcException(CodexRpcErrorKind.ProcessExited, "app-server exited"));
        }
        catch (OperationCanceledException)
        {
            // Normal during cancellation and process cleanup.
        }
        catch (IOException exception)
        {
            replies.Fail(new CodexRpcException(CodexRpcErrorKind.ProcessExited, "app-server closed", exception));
        }
    }

    private static async Task DrainErrorAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            while (await reader.ReadLineAsync(cancellationToken) is not null)
            {
                // Intentionally discard stderr. It may contain account or environment details.
            }
        }
        catch (OperationCanceledException)
        {
            // Normal during cleanup.
        }
        catch (IOException)
        {
            // A closed stderr pipe is expected when the short-lived process is terminated.
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // The process may have already closed its input pipe.
        }

        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or AggregateException)
        {
            Debug.WriteLine($"Codex process cleanup failed: {exception.GetType().Name}");
        }
    }
}

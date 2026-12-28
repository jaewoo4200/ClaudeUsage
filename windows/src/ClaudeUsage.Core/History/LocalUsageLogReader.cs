using System.Buffers;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ClaudeUsage.Core.History;

/// <summary>
/// Reads JSON lines with bounded memory, however large a single tool result or attachment is.
/// </summary>
public static partial class LocalUsageLogReader
{
    /// <summary>A longer line is dropped whole and makes the result incomplete.</summary>
    public const int MaximumLineBytes = 4 * 1024 * 1024;

    private const int ChunkBytes = 64 * 1024;

    /// <summary>The largest whole number up to which every double is exact.</summary>
    private const double MaximumExactDouble = 1L << 53;

    // The default of 64 levels would drop lines that hold deeply nested tool output.
    private static readonly JsonDocumentOptions ParseOptions = new() { MaxDepth = 512 };

    /// <summary>
    /// Passes every non-empty line to <paramref name="body"/>. The memory is only valid during
    /// the call. The last line counts even without a line break.
    /// </summary>
    /// <returns>False when a line was too long or the file could not be read to its end.</returns>
    /// <exception cref="OperationCanceledException">The read was cancelled.</exception>
    public static bool ForEachLine(
        string path,
        Action<ReadOnlyMemory<byte>> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(body);
        var chunk = ArrayPool<byte>.Shared.Rent(ChunkBytes);
        try
        {
            // The command line tools keep their log open and may rename it while it is read.
            using var stream = new FileStream(path, new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.ReadWrite | FileShare.Delete,
                Options = FileOptions.SequentialScan,
                BufferSize = 0,
            });
            var lines = new LineSplitter(body);
            int read;
            while ((read = stream.Read(chunk, 0, ChunkBytes)) > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                lines.Append(chunk.AsMemory(0, read));
            }

            lines.EndLine();
            return !lines.HasDroppedLine;
        }
        catch (Exception exception) when (IsFileSystemError(exception))
        {
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(chunk);
        }
    }

    /// <summary>
    /// Like <see cref="ForEachLine"/>, for the lines that hold a JSON object. Lines that are not
    /// valid JSON, such as one that is still being written, are skipped.
    /// </summary>
    /// <param name="path">The log file.</param>
    /// <param name="isRelevant">A cheap check on the raw bytes that runs before parsing.</param>
    /// <param name="body">Receives the object. It is only valid during the call.</param>
    /// <param name="cancellationToken">Stops the read between two blocks.</param>
    public static bool ForEachRecord(
        string path,
        Func<ReadOnlyMemory<byte>, bool>? isRelevant,
        Action<JsonElement> body,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(body);
        return ForEachLine(
            path,
            line =>
            {
                if (isRelevant is null || isRelevant(line))
                {
                    ReadRecord(line, body);
                }
            },
            cancellationToken);
    }

    /// <summary>
    /// A whole number from zero up, written as a JSON number or as digits in a string. Anything
    /// else, including <c>true</c>, <c>1.5</c> and <c>null</c>, is not a count.
    /// </summary>
    public static long? ReadCount(JsonElement value)
    {
        var count = value.ValueKind switch
        {
            JsonValueKind.Number => ReadWholeNumber(value),
            JsonValueKind.String => long.TryParse(
                value.GetString(),
                NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture,
                out var text)
                ? text
                : null,
            _ => (long?)null,
        };
        return count >= 0 ? count : null;
    }

    public static string? ReadString(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    /// <summary>Accepts ISO 8601 date-times that name their offset. Others are not a point in time.</summary>
    public static DateTimeOffset? ReadTimestamp(string? text) =>
        text is not null
        && InternetDateTime().IsMatch(text)
        && DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var timestamp)
            ? timestamp
            : null;

    internal static bool IsFileSystemError(Exception exception) => exception is
        IOException or
        UnauthorizedAccessException or
        NotSupportedException or
        System.Security.SecurityException;

    private static void ReadRecord(ReadOnlyMemory<byte> line, Action<JsonElement> body)
    {
        try
        {
            using var document = JsonDocument.Parse(line, ParseOptions);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                body(document.RootElement);
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // Half-written lines, foreign text, and strings with broken escapes are not usage
            // records. The rest of the file is still good.
        }
    }

    private static long? ReadWholeNumber(JsonElement value)
    {
        if (value.TryGetInt64(out var integer))
        {
            return integer;
        }

        // 10.0 and 1e3 are whole numbers too.
        return value.TryGetDouble(out var number)
               && double.IsInteger(number)
               && Math.Abs(number) <= MaximumExactDouble
            ? (long)number
            : null;
    }

    [GeneratedRegex(
        @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2}(\.[0-9]+)?(Z|[+-][0-9]{2}:?[0-9]{2})\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex InternetDateTime();

    /// <summary>Joins the pieces of a line that spans several blocks.</summary>
    private sealed class LineSplitter(Action<ReadOnlyMemory<byte>> body)
    {
        private static readonly byte[] ByteOrderMark = [0xEF, 0xBB, 0xBF];

        private readonly ArrayBufferWriter<byte> _line = new(ChunkBytes);
        private bool _isDropping;
        private bool _isFirstLine = true;

        public bool HasDroppedLine { get; private set; }

        public void Append(ReadOnlyMemory<byte> chunk)
        {
            while (!chunk.IsEmpty)
            {
                var end = chunk.Span.IndexOf((byte)'\n');
                Add(end < 0 ? chunk.Span : chunk.Span[..end]);
                if (end < 0)
                {
                    return;
                }

                EndLine();
                chunk = chunk[(end + 1)..];
            }
        }

        public void EndLine()
        {
            var line = _line.WrittenMemory;
            if (_isFirstLine && line.Span.StartsWith(ByteOrderMark))
            {
                line = line[ByteOrderMark.Length..];
            }

            if (line.Span.EndsWith("\r"u8))
            {
                line = line[..^1];
            }

            if (!line.IsEmpty)
            {
                body(line);
            }

            _line.ResetWrittenCount();
            _isDropping = false;
            _isFirstLine = false;
        }

        private void Add(ReadOnlySpan<byte> piece)
        {
            if (_isDropping)
            {
                return;
            }

            if (_line.WrittenCount + piece.Length > MaximumLineBytes)
            {
                _line.ResetWrittenCount();
                _isDropping = true;
                HasDroppedLine = true;
                return;
            }

            _line.Write(piece);
        }
    }
}

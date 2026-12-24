using System.Text;
using System.Text.Json;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>Size-limited, read-only access to files that belong to the Codex app.</summary>
internal static class CodexPetFile
{
    /// <summary>Never blocks Codex from writing, replacing or deleting the file.</summary>
    /// <exception cref="IOException">The file does not exist or is in use.</exception>
    /// <exception cref="UnauthorizedAccessException">The file must not be read.</exception>
    public static FileStream Open(string path) => new(
        path,
        FileMode.Open,
        FileAccess.Read,
        FileShare.ReadWrite | FileShare.Delete);

    /// <summary>Null when there is no such regular file. A link is not one, as on macOS.</summary>
    public static FileInfo? RegularFile(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists && file.LinkTarget is null ? file : null;
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            return null;
        }
    }

    /// <summary>Null when the file is missing, empty, unreadable or larger than allowed.</summary>
    public static byte[]? Read(string path, int maximumBytes)
    {
        if (RegularFile(path) is null)
        {
            return null;
        }

        try
        {
            using var stream = Open(path);
            var length = stream.Length;
            if (length < 1 || length > maximumBytes)
            {
                return null;
            }

            var bytes = new byte[length];
            var count = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            return bytes[..count];
        }
        catch (Exception exception) when (IsUnreadable(exception))
        {
            return null;
        }
    }

    /// <summary>Null when the bytes are not a JSON object.</summary>
    public static JsonDocument? ParseObject(byte[] json)
    {
        try
        {
            var document = JsonDocument.Parse(WithoutByteOrderMark(json));
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                return document;
            }

            document.Dispose();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static ReadOnlyMemory<byte> WithoutByteOrderMark(byte[] utf8) =>
        utf8.AsSpan().StartsWith(Encoding.UTF8.Preamble)
            ? utf8.AsMemory(Encoding.UTF8.Preamble.Length)
            : utf8;

    public static bool IsUnreadable(Exception exception) => exception
        is IOException
        or UnauthorizedAccessException
        or ArgumentException
        or NotSupportedException;
}

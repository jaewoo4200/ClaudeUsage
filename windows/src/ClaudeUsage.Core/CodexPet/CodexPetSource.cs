namespace ClaudeUsage.Core.CodexPet;

/// <summary>Where the encoded sheet of a pet is stored: a file of its own or a part of an archive.</summary>
/// <param name="Name">The name shown to the user.</param>
/// <param name="Rows">The number of rows the sheet must have, or null when any version is fine.</param>
/// <param name="FilePath">The image file, or the archive holding it.</param>
/// <param name="Offset">Where the image starts in the file.</param>
/// <param name="Length">Size of the encoded image in bytes.</param>
/// <param name="Revision">Changes whenever the pet has to be decoded again.</param>
public sealed record CodexPetSource(
    string Name,
    int? Rows,
    string FilePath,
    long Offset,
    int Length,
    string Revision)
{
    public const int MaximumBytes = 32 * 1024 * 1024;

    /// <exception cref="IOException">The file is gone or shorter than it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The file cannot be read any more.</exception>
    public byte[] ReadBytes()
    {
        using var stream = CodexPetFile.Open(FilePath);
        stream.Seek(Offset, SeekOrigin.Begin);
        var bytes = new byte[Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}

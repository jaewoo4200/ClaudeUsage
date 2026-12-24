using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ClaudeUsage.Core.CodexPet;

/// <summary>Tells whether a file really lives inside a directory.</summary>
internal static class PathContainment
{
    private const uint ShareReadWriteDelete = 0x1 | 0x2 | 0x4;
    private const uint OpenExisting = 3;
    private const uint AllowDirectories = 0x02000000;
    private const uint DeviceNames = 0x2;
    private const int InitialPathLength = 512;

    /// <summary>
    /// Checks the path as written and the path behind every link, because a folder on the way may
    /// itself be a junction. A path that cannot be opened is not inside.
    /// </summary>
    public static bool IsInside(string path, string directory) =>
        StartsWithDirectory(Path.GetFullPath(path), Path.GetFullPath(directory))
        && FinalPath(path) is { } target
        && FinalPath(directory) is { } root
        && StartsWithDirectory(target, root);

    private static bool StartsWithDirectory(string path, string directory) =>
        path.StartsWith(
            Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    private static string? FinalPath(string path)
    {
        using var handle = CreateFileW(
            Path.GetFullPath(path),
            desiredAccess: 0,
            ShareReadWriteDelete,
            securityAttributes: 0,
            OpenExisting,
            AllowDirectories,
            templateFile: 0);
        if (handle.IsInvalid)
        {
            return null;
        }

        var buffer = new char[InitialPathLength];
        var length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, DeviceNames);
        if (length > buffer.Length)
        {
            buffer = new char[length];
            length = GetFinalPathNameByHandleW(handle, buffer, (uint)buffer.Length, DeviceNames);
        }

        return length > 0 && length <= buffer.Length ? new string(buffer, 0, (int)length) : null;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        nint securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        nint templateFile);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandleW(
        SafeFileHandle file,
        [Out] char[] filePath,
        uint filePathLength,
        uint flags);
}

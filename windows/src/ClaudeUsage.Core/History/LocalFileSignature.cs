using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace ClaudeUsage.Core.History;

/// <summary>
/// Tells whether a file is still the same one with the same content. The change time moves even
/// when a tool restores the last write time after replacing the content.
/// </summary>
public readonly record struct LocalFileSignature(
    ulong VolumeSerial,
    ulong FileIdLow,
    ulong FileIdHigh,
    long Size,
    long LastWriteTime,
    long ChangeTime)
{
    /// <returns>
    /// Null when the file is missing or its file system cannot identify files, for example FAT
    /// and some network shares.
    /// </returns>
    public static LocalFileSignature? TryRead(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var handle = File.OpenHandle(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            return TryRead(handle);
        }
        catch (Exception exception) when (LocalUsageLogReader.IsFileSystemError(exception))
        {
            return null;
        }
    }

    // Size and times come from the open file: a directory listing may still show older values.
    private static LocalFileSignature? TryRead(SafeFileHandle handle) =>
        NativeMethods.GetFileInformationByHandleEx(
            handle,
            NativeMethods.FileBasicInfo,
            out NativeMethods.BasicInfo basic,
            (uint)Marshal.SizeOf<NativeMethods.BasicInfo>())
        && NativeMethods.GetFileInformationByHandleEx(
            handle,
            NativeMethods.FileIdInfo,
            out NativeMethods.IdInfo id,
            (uint)Marshal.SizeOf<NativeMethods.IdInfo>())
            ? new LocalFileSignature(
                id.VolumeSerialNumber,
                id.FileIdLow,
                id.FileIdHigh,
                RandomAccess.GetLength(handle),
                basic.LastWriteTime,
                basic.ChangeTime)
            : null;

    private static class NativeMethods
    {
        internal const int FileBasicInfo = 0;
        internal const int FileIdInfo = 18;

        [StructLayout(LayoutKind.Sequential)]
        internal struct BasicInfo
        {
            internal long CreationTime;
            internal long LastAccessTime;
            internal long LastWriteTime;
            internal long ChangeTime;
            internal uint FileAttributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct IdInfo
        {
            internal ulong VolumeSerialNumber;
            internal ulong FileIdLow;
            internal ulong FileIdHigh;
        }

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetFileInformationByHandleEx(
            SafeFileHandle file,
            int informationClass,
            out BasicInfo information,
            uint bufferSize);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetFileInformationByHandleEx(
            SafeFileHandle file,
            int informationClass,
            out IdInfo information,
            uint bufferSize);
    }
}

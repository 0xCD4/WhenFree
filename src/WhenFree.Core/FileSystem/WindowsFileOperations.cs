using System.Runtime.InteropServices;
using WhenFree.Core.Worker;

namespace WhenFree.Core.FileSystem;

public sealed class WindowsFileOperations : IFileOperations
{
    public bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    public void DeleteToRecycleBin(string path)
    {
        if (!Exists(path))
            throw new FileNotFoundException("Source no longer exists.", path);

        var operation = new ShFileOpStruct
        {
            wFunc = FileOperationDelete,
            pFrom = path + '\0' + '\0',
            fFlags = FileOperationFlags.AllowUndo | FileOperationFlags.NoConfirmation |
                     FileOperationFlags.Silent | FileOperationFlags.NoErrorUi
        };
        var result = SHFileOperation(ref operation);
        if (result != 0) throw new IOException($"Recycle Bin delete failed (Win32 {result}).", ErrorClassifier.HResultFromWin32(result));
        if (operation.fAnyOperationsAborted) throw new OperationCanceledException("Recycle Bin delete was cancelled.");
    }

    public void Move(string source, string destination)
    {
        if (File.Exists(destination) || Directory.Exists(destination))
            throw new IOException("Destination already exists.", ErrorClassifier.HResultFromWin32(ErrorClassifier.ErrorAlreadyExists));

        var parent = Path.GetDirectoryName(destination);
        if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
            throw new DirectoryNotFoundException("Destination directory does not exist.");

        if (File.Exists(source)) File.Move(source, destination, false);
        else if (Directory.Exists(source)) Directory.Move(source, destination);
        else throw new FileNotFoundException("Source no longer exists.", source);
    }

    private const uint FileOperationDelete = 3;
    [Flags]
    private enum FileOperationFlags : ushort
    {
        Silent = 0x0004,
        NoConfirmation = 0x0010,
        AllowUndo = 0x0040,
        NoErrorUi = 0x0400
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public IntPtr hwnd;
        public uint wFunc;
        [MarshalAs(UnmanagedType.LPWStr)] public string pFrom;
        [MarshalAs(UnmanagedType.LPWStr)] public string? pTo;
        public FileOperationFlags fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOpStruct operation);
}

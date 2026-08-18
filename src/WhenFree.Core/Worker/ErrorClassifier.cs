using WhenFree.Core.Models;

namespace WhenFree.Core.Worker;

public static class ErrorClassifier
{
    public const int ErrorAccessDenied = 5;
    public const int ErrorSharingViolation = 32;
    public const int ErrorLockViolation = 33;
    public const int ErrorAlreadyExists = 183;
    public const int ErrorUserMappedFile = 1224;

    public static int HResultFromWin32(int code) => unchecked((int)(0x80070000u | (uint)code));
    public static int Win32Code(Exception exception) => exception.HResult & 0xFFFF;

    public static ErrorKind Classify(Exception exception, string? source = null)
    {
        var code = Win32Code(exception);
        if (code is ErrorSharingViolation or ErrorLockViolation or ErrorUserMappedFile)
            return ErrorKind.Retryable;

        if (code == ErrorAccessDenied && source is not null && IsExclusivelyLocked(source))
            return ErrorKind.Retryable;

        return ErrorKind.Permanent;
    }

    public static bool IsExclusivelyLocked(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException ex) when (Win32Code(ex) is ErrorSharingViolation or ErrorLockViolation) { return true; }
        catch (UnauthorizedAccessException) { return false; }
    }
}

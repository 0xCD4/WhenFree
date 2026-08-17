using WhenFree.Core.FileSystem;

namespace WhenFree.Core.Worker;

public sealed record ErrorClassification(bool Retryable, string Reason);

/// <summary>
/// Splits filesystem errors into "likely temporary — wait and retry" and
/// "permanent — give up and tell the user". Only in-use style conditions are
/// retried; permission problems, bad paths etc. fail immediately.
/// </summary>
public static class ErrorClassifier
{
    private const int FileNotFound = 2;
    private const int PathNotFound = 3;
    private const int AccessDenied = 5;
    private const int SharingViolation = 32;
    private const int LockViolation = 33;
    private const int DirNotEmpty = 145;
    private const int PathTooLong = 206;
    private const int UserMappedFile = 1224;

    public static ErrorClassification Classify(Exception ex, string sourcePath, IFileOperations fs)
    {
        int win32Code = ex.HResult & 0xFFFF;
        return win32Code switch
        {
            SharingViolation or LockViolation or UserMappedFile
                => new(Retryable: true, "in use by another process"),
            // A recursive folder delete can transiently hit "not empty" while
            // child deletes are still pending — worth retrying.
            DirNotEmpty
                => new(Retryable: true, "folder still contains files that are closing"),
            // Access denied is ambiguous on Windows: a running .exe or a
            // memory-mapped file also reports it. Probe the lock to decide.
            AccessDenied
                => ClassifyAccessDenied(sourcePath, fs),
            FileNotFound or PathNotFound
                => new(Retryable: false, "path not found"),
            PathTooLong
                => new(Retryable: false, "path too long"),
            _ when ex is UnauthorizedAccessException
                => ClassifyAccessDenied(sourcePath, fs),
            _ => new(Retryable: false, ex.Message),
        };
    }

    private static ErrorClassification ClassifyAccessDenied(string sourcePath, IFileOperations fs)
    {
        return fs.ProbeLock(sourcePath) == LockProbeResult.Locked
            ? new(Retryable: true, "in use by another process")
            : new(Retryable: false, "access denied (check permissions or the read-only attribute)");
    }
}

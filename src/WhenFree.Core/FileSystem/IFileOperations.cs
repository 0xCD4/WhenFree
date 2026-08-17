namespace WhenFree.Core.FileSystem;

public enum LockProbeResult
{
    /// <summary>The file could be opened exclusively — it is not locked.</summary>
    Free,
    /// <summary>Another process holds the file open without sharing.</summary>
    Locked,
    /// <summary>Opening was denied for permission reasons (ACL, read-only attribute).</summary>
    PermissionDenied,
    /// <summary>Could not determine (e.g. directories are not probed).</summary>
    Unknown,
}

/// <summary>Thin filesystem abstraction so queue/retry logic is unit-testable.</summary>
public interface IFileOperations
{
    bool FileExists(string path);
    bool DirectoryExists(string path);
    void DeleteFile(string path);
    void DeleteDirectory(string path);
    void MoveFile(string source, string destination);
    void MoveDirectory(string source, string destination);
    LockProbeResult ProbeLock(string path);
}

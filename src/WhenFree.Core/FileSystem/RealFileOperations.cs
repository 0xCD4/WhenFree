namespace WhenFree.Core.FileSystem;

public sealed class RealFileOperations : IFileOperations
{
    private const int SharingViolation = 32;
    private const int LockViolation = 33;

    public bool FileExists(string path) => File.Exists(path);
    public bool DirectoryExists(string path) => Directory.Exists(path);
    public void DeleteFile(string path) => File.Delete(path);
    public void DeleteDirectory(string path) => Directory.Delete(path, recursive: true);
    public void MoveFile(string source, string destination) => File.Move(source, destination);
    public void MoveDirectory(string source, string destination) => Directory.Move(source, destination);

    /// <summary>
    /// Tries to open the file exclusively to tell "in use" apart from a real
    /// permission problem. Never forces anything — a failed open is just released.
    /// </summary>
    public LockProbeResult ProbeLock(string path)
    {
        if (Directory.Exists(path))
            return LockProbeResult.Unknown;
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return LockProbeResult.Free;
        }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is SharingViolation or LockViolation)
        {
            return LockProbeResult.Locked;
        }
        catch (UnauthorizedAccessException)
        {
            return LockProbeResult.PermissionDenied;
        }
        catch
        {
            return LockProbeResult.Unknown;
        }
    }
}

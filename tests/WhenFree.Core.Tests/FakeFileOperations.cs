using WhenFree.Core.FileSystem;

namespace WhenFree.Core.Tests;

/// <summary>In-memory filesystem fake with scriptable failures per path.</summary>
public sealed class FakeFileOperations : IFileOperations
{
    public HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> Directories { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, Queue<Exception>> FailuresBySource { get; } = new(StringComparer.OrdinalIgnoreCase);
    public LockProbeResult ProbeResult { get; set; } = LockProbeResult.Free;
    public int OperationCalls { get; private set; }

    public static IOException SharingViolation()
        => new("The process cannot access the file because it is being used by another process.",
            unchecked((int)0x80070020));

    public void FailNext(string path, Exception exception)
    {
        if (!FailuresBySource.TryGetValue(path, out Queue<Exception>? queue))
            FailuresBySource[path] = queue = new Queue<Exception>();
        queue.Enqueue(exception);
    }

    public bool FileExists(string path) => Files.Contains(path);
    public bool DirectoryExists(string path) => Directories.Contains(path);

    public void DeleteFile(string path)
    {
        Attempt(path);
        Files.Remove(path);
    }

    public void DeleteDirectory(string path)
    {
        Attempt(path);
        Directories.Remove(path);
    }

    public void MoveFile(string source, string destination)
    {
        Attempt(source);
        Files.Remove(source);
        Files.Add(destination);
    }

    public void MoveDirectory(string source, string destination)
    {
        Attempt(source);
        Directories.Remove(source);
        Directories.Add(destination);
    }

    public LockProbeResult ProbeLock(string path) => ProbeResult;

    private void Attempt(string path)
    {
        OperationCalls++;
        if (FailuresBySource.TryGetValue(path, out Queue<Exception>? queue) && queue.Count > 0)
            throw queue.Dequeue();
    }
}

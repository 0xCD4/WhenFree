using WhenFree.Core.FileSystem;

namespace WhenFree.Core.Tests;

public sealed class RealFileOperationTests
{
    [Fact]
    public void Move_and_rename_real_file()
    {
        using var temp = new TemporaryDirectory();
        var source = Path.Combine(temp.Path, "source.txt");
        var moved = Path.Combine(temp.Path, "moved.txt");
        var renamed = Path.Combine(temp.Path, "renamed.txt");
        File.WriteAllText(source, "test");
        var fs = new WindowsFileOperations();
        fs.Move(source, moved);
        fs.Move(moved, renamed);
        Assert.True(File.Exists(renamed));
    }

    [Fact]
    public void Exclusive_lock_produces_retryable_error()
    {
        using var temp = new TemporaryDirectory();
        var path = Path.Combine(temp.Path, "locked.txt");
        File.WriteAllText(path, "test");
        using var lockStream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var error = Assert.ThrowsAny<IOException>(() => File.Move(path, Path.Combine(temp.Path, "other.txt")));
        Assert.Equal(WhenFree.Core.Models.ErrorKind.Retryable, WhenFree.Core.Worker.ErrorClassifier.Classify(error, path));
    }
}

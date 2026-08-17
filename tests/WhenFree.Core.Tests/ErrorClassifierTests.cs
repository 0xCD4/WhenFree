using WhenFree.Core.FileSystem;
using WhenFree.Core.Worker;
using Xunit;

namespace WhenFree.Core.Tests;

public class ErrorClassifierTests
{
    private readonly FakeFileOperations _fs = new();
    private const string Source = @"C:\data\file.txt";

    private static IOException WithWin32Code(int code)
        => new("test", unchecked((int)(0x80070000u | (uint)code)));

    [Theory]
    [InlineData(32)]   // ERROR_SHARING_VIOLATION
    [InlineData(33)]   // ERROR_LOCK_VIOLATION
    [InlineData(1224)] // ERROR_USER_MAPPED_FILE
    [InlineData(145)]  // ERROR_DIR_NOT_EMPTY (transient during recursive delete)
    public void InUseStyleErrors_AreRetryable(int code)
    {
        var result = ErrorClassifier.Classify(WithWin32Code(code), Source, _fs);
        Assert.True(result.Retryable);
    }

    [Theory]
    [InlineData(2)]   // ERROR_FILE_NOT_FOUND
    [InlineData(3)]   // ERROR_PATH_NOT_FOUND
    [InlineData(206)] // ERROR_FILENAME_EXCED_RANGE
    public void PathErrors_ArePermanent(int code)
    {
        var result = ErrorClassifier.Classify(WithWin32Code(code), Source, _fs);
        Assert.False(result.Retryable);
    }

    [Fact]
    public void AccessDenied_WhenFileIsLocked_IsRetryable()
    {
        // A running .exe or memory-mapped file reports access denied while in use.
        _fs.ProbeResult = LockProbeResult.Locked;
        var result = ErrorClassifier.Classify(WithWin32Code(5), Source, _fs);
        Assert.True(result.Retryable);
    }

    [Fact]
    public void AccessDenied_WhenFileIsFree_IsPermanent()
    {
        _fs.ProbeResult = LockProbeResult.Free;
        var result = ErrorClassifier.Classify(WithWin32Code(5), Source, _fs);
        Assert.False(result.Retryable);
    }

    [Fact]
    public void UnauthorizedAccessException_WithPermissionProbe_IsPermanent()
    {
        _fs.ProbeResult = LockProbeResult.PermissionDenied;
        var result = ErrorClassifier.Classify(new UnauthorizedAccessException("denied"), Source, _fs);
        Assert.False(result.Retryable);
    }

    [Fact]
    public void UnknownIOException_IsPermanent()
    {
        var result = ErrorClassifier.Classify(new IOException("disk on fire", unchecked((int)0x80070573)), Source, _fs);
        Assert.False(result.Retryable);
    }
}

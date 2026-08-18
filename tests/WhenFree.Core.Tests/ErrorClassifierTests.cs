using WhenFree.Core.Models;
using WhenFree.Core.Worker;

namespace WhenFree.Core.Tests;

public sealed class ErrorClassifierTests
{
    [Theory]
    [InlineData(ErrorClassifier.ErrorSharingViolation)]
    [InlineData(ErrorClassifier.ErrorLockViolation)]
    [InlineData(ErrorClassifier.ErrorUserMappedFile)]
    public void Lock_codes_are_retryable(int code)
    {
        var error = new IOException("temporary", ErrorClassifier.HResultFromWin32(code));
        Assert.Equal(ErrorKind.Retryable, ErrorClassifier.Classify(error));
    }

    [Theory]
    [InlineData(ErrorClassifier.ErrorAccessDenied)]
    [InlineData(ErrorClassifier.ErrorAlreadyExists)]
    [InlineData(3)]
    public void Non_lock_codes_are_permanent(int code)
    {
        var error = new IOException("permanent", ErrorClassifier.HResultFromWin32(code));
        Assert.Equal(ErrorKind.Permanent, ErrorClassifier.Classify(error));
    }
}

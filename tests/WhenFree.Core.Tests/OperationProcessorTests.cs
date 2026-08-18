using WhenFree.Core.FileSystem;
using WhenFree.Core.Models;
using WhenFree.Core.Worker;

namespace WhenFree.Core.Tests;

public sealed class OperationProcessorTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 17, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Successful_delete_completes()
    {
        var fs = new FakeFileOperations();
        var source = fs.Add("source");
        var result = Processor(fs).Process(Job(OperationType.Delete, source), new AppSettings());
        Assert.Equal(OperationStatus.Completed, result.Operation.Status);
        Assert.False(fs.Exists(source));
    }

    [Theory]
    [InlineData(OperationType.Move)]
    [InlineData(OperationType.Rename)]
    public void Successful_move_or_rename_completes(OperationType type)
    {
        var fs = new FakeFileOperations();
        var source = fs.Add("source");
        var destination = "destination";
        var result = Processor(fs).Process(Job(type, source, destination), new AppSettings());
        Assert.Equal(OperationStatus.Completed, result.Operation.Status);
        Assert.True(fs.Exists(destination));
    }

    [Fact]
    public void Locked_file_is_retried()
    {
        var fs = new FakeFileOperations { Error = new IOException("locked", ErrorClassifier.HResultFromWin32(ErrorClassifier.ErrorSharingViolation)) };
        var source = fs.Add("locked");
        var result = Processor(fs).Process(Job(OperationType.Delete, source), new AppSettings { CheckIntervalSeconds = 5 });
        Assert.Equal(OperationStatus.Waiting, result.Operation.Status);
        Assert.Equal(1, result.Operation.AttemptCount);
        Assert.Equal(Now.AddSeconds(5), result.Operation.NextAttemptAt);
    }

    [Fact]
    public void Missing_delete_source_is_already_complete()
    {
        var result = Processor(new FakeFileOperations()).Process(Job(OperationType.Delete, "missing"), new AppSettings());
        Assert.Equal(OperationStatus.Completed, result.Operation.Status);
    }

    [Fact]
    public void Missing_move_source_fails()
    {
        var result = Processor(new FakeFileOperations()).Process(Job(OperationType.Move, "missing", "target"), new AppSettings());
        Assert.Equal(OperationStatus.Failed, result.Operation.Status);
    }

    [Fact]
    public void Existing_destination_fails_without_overwrite()
    {
        var fs = new FakeFileOperations();
        var source = fs.Add("source");
        fs.Add("target");
        var result = Processor(fs).Process(Job(OperationType.Move, source, "target"), new AppSettings());
        Assert.Equal(OperationStatus.Failed, result.Operation.Status);
        Assert.True(fs.Exists(source));
    }

    [Fact]
    public void Cancelled_operation_is_not_run()
    {
        var fs = new FakeFileOperations();
        var source = fs.Add("source");
        var job = Job(OperationType.Delete, source) with { Status = OperationStatus.Cancelled };
        var result = Processor(fs).Process(job, new AppSettings());
        Assert.False(result.Changed);
        Assert.True(fs.Exists(source));
    }

    [Fact]
    public void Permanent_error_fails_immediately()
    {
        var fs = new FakeFileOperations { Error = new UnauthorizedAccessException("denied") };
        var source = fs.Add("source");
        var result = Processor(fs).Process(Job(OperationType.Delete, source), new AppSettings());
        Assert.Equal(OperationStatus.Failed, result.Operation.Status);
    }

    private static OperationProcessor Processor(IFileOperations fs) => new(fs, () => Now);
    private static QueuedOperation Job(OperationType type, string source, string? destination = null) =>
        new() { Operation = type, Source = source, Destination = destination, CreatedAt = Now };

    private sealed class FakeFileOperations : IFileOperations
    {
        private readonly HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);
        public Exception? Error { get; init; }
        public string Add(string path) { _paths.Add(path); return path; }
        public bool Exists(string path) => _paths.Contains(path);
        public void DeleteToRecycleBin(string path)
        {
            if (Error is not null) throw Error;
            _paths.Remove(path);
        }
        public void Move(string source, string destination)
        {
            if (Error is not null) throw Error;
            if (_paths.Contains(destination)) throw new IOException("exists", ErrorClassifier.HResultFromWin32(ErrorClassifier.ErrorAlreadyExists));
            _paths.Remove(source); _paths.Add(destination);
        }
    }
}

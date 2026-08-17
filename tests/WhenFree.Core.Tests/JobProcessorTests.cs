using WhenFree.Core.FileSystem;
using WhenFree.Core.Models;
using WhenFree.Core.Worker;
using Xunit;

namespace WhenFree.Core.Tests;

public class JobProcessorTests
{
    private readonly FakeFileOperations _fs = new();
    private readonly RetryPolicy _policy = new();
    private readonly JobProcessor _processor;
    private readonly DateTimeOffset _now = DateTimeOffset.Now;

    private const string SourceFile = @"C:\data\report.zip";
    private const string SourceDir = @"C:\data\project";

    public JobProcessorTests()
    {
        _processor = new JobProcessor(_fs, _policy);
        _fs.Directories.Add(@"C:\data");
        _fs.Directories.Add(@"C:\target");
    }

    private QueuedJob NewJob(JobOperation op, string source, string? destination = null) => new()
    {
        Operation = op,
        Source = source,
        Destination = destination,
        CreatedAt = _now,
        NextAttemptAt = _now,
    };

    [Fact]
    public void Delete_UnlockedFile_Completes()
    {
        _fs.Files.Add(SourceFile);
        var job = NewJob(JobOperation.Delete, SourceFile);

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Completed, outcome.Kind);
        Assert.Equal(JobStatus.Completed, job.Status);
        Assert.DoesNotContain(SourceFile, _fs.Files);
    }

    [Fact]
    public void Delete_MissingSource_CompletesCleanly()
    {
        var job = NewJob(JobOperation.Delete, SourceFile);

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Completed, outcome.Kind);
        Assert.Equal(0, _fs.OperationCalls);
    }

    [Fact]
    public void Move_MissingSource_FailsPermanently()
    {
        var job = NewJob(JobOperation.Move, SourceFile, @"C:\target\report.zip");

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal(0, _fs.OperationCalls);
    }

    [Fact]
    public void Delete_LockedFile_SchedulesRetryWithBackoff()
    {
        _fs.Files.Add(SourceFile);
        _fs.FailNext(SourceFile, FakeFileOperations.SharingViolation());
        var job = NewJob(JobOperation.Delete, SourceFile);

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Retrying, outcome.Kind);
        Assert.Equal(JobStatus.Waiting, job.Status);
        Assert.Equal(1, job.AttemptCount);
        Assert.Equal(_now + _policy.InitialDelay, job.NextAttemptAt);
        Assert.Contains(SourceFile, _fs.Files);
    }

    [Fact]
    public void Retry_BacksOffExponentially_UpToCap()
    {
        _fs.Files.Add(SourceFile);
        var job = NewJob(JobOperation.Delete, SourceFile);
        var expected = new[] { 2, 4, 8, 16, 32, 60, 60 };

        foreach (int seconds in expected)
        {
            _fs.FailNext(SourceFile, FakeFileOperations.SharingViolation());
            var outcome = _processor.Process(job, _now);
            Assert.Equal(OutcomeKind.Retrying, outcome.Kind);
            Assert.Equal(_now + TimeSpan.FromSeconds(seconds), job.NextAttemptAt);
        }
    }

    [Fact]
    public void Delete_LockReleased_SucceedsOnLaterAttempt()
    {
        _fs.Files.Add(SourceFile);
        _fs.FailNext(SourceFile, FakeFileOperations.SharingViolation());
        var job = NewJob(JobOperation.Delete, SourceFile);

        Assert.Equal(OutcomeKind.Retrying, _processor.Process(job, _now).Kind);
        Assert.Equal(OutcomeKind.Completed, _processor.Process(job, _now).Kind);
        Assert.DoesNotContain(SourceFile, _fs.Files);
    }

    [Fact]
    public void Move_DestinationExists_FailsWithoutTouchingFiles()
    {
        _fs.Files.Add(SourceFile);
        _fs.Files.Add(@"C:\target\report.zip");
        var job = NewJob(JobOperation.Move, SourceFile, @"C:\target\report.zip");

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Contains("destination already exists", outcome.Message);
        Assert.Equal(0, _fs.OperationCalls);
        Assert.Contains(SourceFile, _fs.Files);
    }

    [Fact]
    public void Move_DestinationFolderMissing_FailsPermanently()
    {
        _fs.Files.Add(SourceFile);
        var job = NewJob(JobOperation.Move, SourceFile, @"C:\nowhere\report.zip");

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Equal(0, _fs.OperationCalls);
    }

    [Fact]
    public void MoveDirectory_AcrossDrives_FailsPermanently()
    {
        _fs.Directories.Add(SourceDir);
        _fs.Directories.Add(@"D:\backup");
        var job = NewJob(JobOperation.Move, SourceDir, @"D:\backup\project");

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Contains("different drive", outcome.Message);
    }

    [Fact]
    public void Rename_UnlockedFile_Completes()
    {
        _fs.Files.Add(SourceFile);
        var job = NewJob(JobOperation.Rename, SourceFile, @"C:\data\archive.zip");

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Completed, outcome.Kind);
        Assert.Contains(@"C:\data\archive.zip", _fs.Files);
        Assert.DoesNotContain(SourceFile, _fs.Files);
    }

    [Fact]
    public void Delete_AccessDeniedButLocked_Retries()
    {
        _fs.Files.Add(SourceFile);
        _fs.ProbeResult = LockProbeResult.Locked;
        _fs.FailNext(SourceFile, new UnauthorizedAccessException("in use disguised as denied"));
        var job = NewJob(JobOperation.Delete, SourceFile);

        Assert.Equal(OutcomeKind.Retrying, _processor.Process(job, _now).Kind);
    }

    [Fact]
    public void Delete_AccessDeniedByPermissions_FailsPermanently()
    {
        _fs.Files.Add(SourceFile);
        _fs.ProbeResult = LockProbeResult.PermissionDenied;
        _fs.FailNext(SourceFile, new UnauthorizedAccessException("really denied"));
        var job = NewJob(JobOperation.Delete, SourceFile);

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Contains("access denied", outcome.Message);
    }

    [Fact]
    public void ExpiredJob_StillLocked_FailsPermanently()
    {
        _fs.Files.Add(SourceFile);
        _fs.FailNext(SourceFile, FakeFileOperations.SharingViolation());
        var job = NewJob(JobOperation.Delete, SourceFile);
        job.CreatedAt = _now - TimeSpan.FromDays(8);

        var outcome = _processor.Process(job, _now);

        Assert.Equal(OutcomeKind.Failed, outcome.Kind);
        Assert.Contains("gave up", outcome.Message);
    }

    [Fact]
    public void Move_NoDestination_FailsPermanently()
    {
        _fs.Files.Add(SourceFile);
        var job = NewJob(JobOperation.Move, SourceFile, destination: null);

        Assert.Equal(OutcomeKind.Failed, _processor.Process(job, _now).Kind);
    }
}

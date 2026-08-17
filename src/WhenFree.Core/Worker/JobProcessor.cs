using WhenFree.Core.FileSystem;
using WhenFree.Core.Models;

namespace WhenFree.Core.Worker;

public enum OutcomeKind
{
    Completed,
    Retrying,
    Failed,
}

public sealed record JobOutcome(OutcomeKind Kind, string Message);

/// <summary>
/// Executes one attempt of a queued job and updates the job's retry state.
/// Pure over <see cref="IFileOperations"/> so it is fully unit-testable.
/// </summary>
public sealed class JobProcessor
{
    private readonly IFileOperations _fs;
    private readonly RetryPolicy _policy;

    public JobProcessor(IFileOperations fs, RetryPolicy policy)
    {
        _fs = fs;
        _policy = policy;
    }

    public JobOutcome Process(QueuedJob job, DateTimeOffset now)
    {
        JobOutcome outcome = Attempt(job, now);
        switch (outcome.Kind)
        {
            case OutcomeKind.Completed:
                job.Status = JobStatus.Completed;
                break;
            case OutcomeKind.Failed:
                job.Status = JobStatus.Failed;
                job.LastError = outcome.Message;
                break;
            case OutcomeKind.Retrying:
                job.AttemptCount++;
                job.LastError = outcome.Message;
                job.NextAttemptAt = now + _policy.NextDelay(job.AttemptCount);
                break;
        }
        return outcome;
    }

    private JobOutcome Attempt(QueuedJob job, DateTimeOffset now)
    {
        bool isDirectory = _fs.DirectoryExists(job.Source);
        bool sourceExists = isDirectory || _fs.FileExists(job.Source);

        if (!sourceExists)
        {
            // For a delete, a vanished source means the goal is already met.
            return job.Operation == JobOperation.Delete
                ? new(OutcomeKind.Completed, "it was already gone")
                : new(OutcomeKind.Failed, "source no longer exists");
        }

        if (job.Operation is JobOperation.Move or JobOperation.Rename)
        {
            JobOutcome? invalid = ValidateDestination(job, isDirectory);
            if (invalid is not null)
                return invalid;
        }

        try
        {
            Execute(job, isDirectory);
            return new(OutcomeKind.Completed, "done");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorClassification cls = ErrorClassifier.Classify(ex, job.Source, _fs);
            if (!cls.Retryable)
                return new(OutcomeKind.Failed, cls.Reason);
            if (_policy.IsExpired(job, now))
                return new(OutcomeKind.Failed,
                    $"still {cls.Reason} after {(int)_policy.MaxJobAge.TotalDays} days — gave up");
            return new(OutcomeKind.Retrying, cls.Reason);
        }
        catch (Exception ex)
        {
            return new(OutcomeKind.Failed, ex.Message);
        }
    }

    private JobOutcome? ValidateDestination(QueuedJob job, bool isDirectory)
    {
        string? dest = job.Destination;
        if (string.IsNullOrWhiteSpace(dest))
            return new(OutcomeKind.Failed, "no destination specified");

        // Never overwrite anything that already exists at the destination.
        if (_fs.FileExists(dest) || _fs.DirectoryExists(dest))
            return new(OutcomeKind.Failed, "destination already exists");

        string? parent = Path.GetDirectoryName(dest);
        if (string.IsNullOrEmpty(parent) || !_fs.DirectoryExists(parent))
            return new(OutcomeKind.Failed, "destination folder does not exist");

        // Directory.Move cannot cross volumes; fail clearly instead of retrying.
        if (isDirectory &&
            !string.Equals(Path.GetPathRoot(job.Source), Path.GetPathRoot(dest),
                StringComparison.OrdinalIgnoreCase))
            return new(OutcomeKind.Failed, "cannot move a folder to a different drive");

        return null;
    }

    private void Execute(QueuedJob job, bool isDirectory)
    {
        switch (job.Operation)
        {
            case JobOperation.Delete:
                if (isDirectory) _fs.DeleteDirectory(job.Source);
                else _fs.DeleteFile(job.Source);
                break;
            case JobOperation.Move:
            case JobOperation.Rename:
                if (isDirectory) _fs.MoveDirectory(job.Source, job.Destination!);
                else _fs.MoveFile(job.Source, job.Destination!);
                break;
            default:
                throw new InvalidOperationException($"Unknown operation: {job.Operation}");
        }
    }
}

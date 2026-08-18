using WhenFree.Core.FileSystem;
using WhenFree.Core.Models;

namespace WhenFree.Core.Worker;

public sealed class OperationProcessor(IFileOperations fileOperations, Func<DateTimeOffset>? clock = null)
{
    private readonly Func<DateTimeOffset> _clock = clock ?? (() => DateTimeOffset.UtcNow);

    public ProcessResult Process(QueuedOperation operation, AppSettings settings, bool force = false)
    {
        var now = _clock();
        if (operation.Status != OperationStatus.Waiting || (!force && operation.NextAttemptAt > now))
            return new(operation, false);

        if (now - operation.CreatedAt > TimeSpan.FromHours(settings.MaxRetryHours))
            return Failed(operation, now, "Maximum retry time reached.", null);

        if (!fileOperations.Exists(operation.Source))
        {
            if (operation.Operation == OperationType.Delete)
                return Completed(operation, now);
            return Failed(operation, now, "Source no longer exists.", 2);
        }

        try
        {
            switch (operation.Operation)
            {
                case OperationType.Delete:
                    fileOperations.DeleteToRecycleBin(operation.Source);
                    break;
                case OperationType.Move:
                case OperationType.Rename:
                    if (string.IsNullOrWhiteSpace(operation.Destination))
                        throw new ArgumentException("Destination is required.");
                    fileOperations.Move(operation.Source, operation.Destination);
                    break;
            }
            return Completed(operation, now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OperationCanceledException)
        {
            var attempt = operation.AttemptCount + 1;
            var code = ErrorClassifier.Win32Code(ex);
            if (ErrorClassifier.Classify(ex, operation.Source) == ErrorKind.Retryable)
            {
                var next = now + RetryPolicy.NextDelay(attempt, TimeSpan.FromSeconds(settings.CheckIntervalSeconds));
                return new(operation with { LastAttemptAt = now, AttemptCount = attempt, NextAttemptAt = next, LastError = ex.Message, LastErrorCode = code }, true);
            }
            return Failed(operation with { AttemptCount = attempt }, now, ex.Message, code);
        }
    }

    private static ProcessResult Completed(QueuedOperation operation, DateTimeOffset now) =>
        new(operation with { Status = OperationStatus.Completed, CompletedAt = now, LastAttemptAt = now, NextAttemptAt = null, LastError = null, LastErrorCode = null }, true);

    private static ProcessResult Failed(QueuedOperation operation, DateTimeOffset now, string error, int? code) =>
        new(operation with { Status = OperationStatus.Failed, LastAttemptAt = now, NextAttemptAt = null, LastError = error, LastErrorCode = code }, true);
}

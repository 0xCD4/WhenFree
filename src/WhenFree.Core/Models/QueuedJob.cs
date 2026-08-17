namespace WhenFree.Core.Models;

public enum JobOperation
{
    Delete,
    Move,
    Rename,
}

public enum JobStatus
{
    Waiting,
    Completed,
    Failed,
}

/// <summary>One queued filesystem operation, persisted as a single JSON file.</summary>
public sealed class QueuedJob
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public JobOperation Operation { get; set; }
    public string Source { get; set; } = "";
    public string? Destination { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public int AttemptCount { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public JobStatus Status { get; set; } = JobStatus.Waiting;
    public string? LastError { get; set; }
}

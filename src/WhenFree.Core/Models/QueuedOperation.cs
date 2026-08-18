using System.Text.Json.Serialization;

namespace WhenFree.Core.Models;

public sealed record QueuedOperation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    [JsonConverter(typeof(JsonStringEnumConverter<OperationType>))]
    public OperationType Operation { get; init; }
    public required string Source { get; init; }
    public string? Destination { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastAttemptAt { get; init; }
    public DateTimeOffset? NextAttemptAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
    public int AttemptCount { get; init; }
    [JsonConverter(typeof(JsonStringEnumConverter<OperationStatus>))]
    public OperationStatus Status { get; init; } = OperationStatus.Waiting;
    public string? LastError { get; init; }
    public int? LastErrorCode { get; init; }
}

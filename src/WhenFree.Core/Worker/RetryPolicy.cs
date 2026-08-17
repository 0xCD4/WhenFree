using WhenFree.Core.Models;

namespace WhenFree.Core.Worker;

/// <summary>Exponential backoff with a cap, plus an overall give-up age.</summary>
public sealed class RetryPolicy
{
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromSeconds(2);
    public double Factor { get; init; } = 2.0;
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(60);
    public TimeSpan MaxJobAge { get; init; } = TimeSpan.FromDays(7);

    /// <param name="attemptCount">Attempts made so far (1 after the first failure).</param>
    public TimeSpan NextDelay(int attemptCount)
    {
        double seconds = InitialDelay.TotalSeconds * Math.Pow(Factor, Math.Max(0, attemptCount - 1));
        return TimeSpan.FromSeconds(Math.Min(seconds, MaxDelay.TotalSeconds));
    }

    public bool IsExpired(QueuedJob job, DateTimeOffset now) => now - job.CreatedAt >= MaxJobAge;
}

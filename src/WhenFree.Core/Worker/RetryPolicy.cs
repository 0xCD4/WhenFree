namespace WhenFree.Core.Worker;

public static class RetryPolicy
{
    public static TimeSpan NextDelay(int attemptCount, TimeSpan baseInterval)
    {
        var exponent = Math.Clamp(attemptCount - 1, 0, 6);
        var seconds = Math.Min(baseInterval.TotalSeconds * Math.Pow(2, exponent), 300);
        return TimeSpan.FromSeconds(seconds);
    }
}

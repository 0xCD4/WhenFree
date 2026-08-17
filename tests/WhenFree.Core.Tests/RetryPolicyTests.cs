using WhenFree.Core.Models;
using WhenFree.Core.Worker;
using Xunit;

namespace WhenFree.Core.Tests;

public class RetryPolicyTests
{
    private readonly RetryPolicy _policy = new();

    [Fact]
    public void NextDelay_GrowsExponentially()
    {
        Assert.Equal(TimeSpan.FromSeconds(2), _policy.NextDelay(1));
        Assert.Equal(TimeSpan.FromSeconds(4), _policy.NextDelay(2));
        Assert.Equal(TimeSpan.FromSeconds(8), _policy.NextDelay(3));
        Assert.Equal(TimeSpan.FromSeconds(16), _policy.NextDelay(4));
    }

    [Fact]
    public void NextDelay_IsCappedAtMaxDelay()
    {
        Assert.Equal(_policy.MaxDelay, _policy.NextDelay(10));
        Assert.Equal(_policy.MaxDelay, _policy.NextDelay(1000));
    }

    [Fact]
    public void NextDelay_HandlesZeroAndNegativeAttemptCounts()
    {
        Assert.Equal(_policy.InitialDelay, _policy.NextDelay(0));
        Assert.Equal(_policy.InitialDelay, _policy.NextDelay(-5));
    }

    [Fact]
    public void IsExpired_TrueOnlyAfterMaxJobAge()
    {
        var now = DateTimeOffset.Now;
        var fresh = new QueuedJob { CreatedAt = now - TimeSpan.FromDays(6) };
        var stale = new QueuedJob { CreatedAt = now - TimeSpan.FromDays(8) };
        Assert.False(_policy.IsExpired(fresh, now));
        Assert.True(_policy.IsExpired(stale, now));
    }
}

using Microsoft.Extensions.Options;
using Project.Services;

namespace backend.UnitTests.Services;

public sealed class AuthAttemptLimiterTest
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void BudgetIsSharedAcrossCaseVariantsAndExpires()
    {
        var clock = new Clock();
        var limiter = new AuthAttemptLimiter(Options.Create(new AuthRateLimitOptions { LoginAttemptsPerAccount = 1 }), clock);
        Assert.True(limiter.TryAcquire("User@example.com"));
        Assert.False(limiter.TryAcquire("user@example.com"));
        clock.Now = clock.Now.AddMinutes(16);
        Assert.True(limiter.TryAcquire("user@example.com"));
    }

    [Fact]
    public void CapacityFailsClosedWithoutResettingExistingBudget()
    {
        var limiter = new AuthAttemptLimiter(Options.Create(new AuthRateLimitOptions { MaxTrackedAccounts = 1, LoginAttemptsPerAccount = 1 }), TimeProvider.System);
        Assert.True(limiter.TryAcquire("one@example.com"));
        Assert.False(limiter.TryAcquire("two@example.com"));
        Assert.False(limiter.TryAcquire("one@example.com"));
    }

    [Fact]
    public void ConcurrentAttemptsCannotExceedBudget()
    {
        var limiter = new AuthAttemptLimiter(Options.Create(new AuthRateLimitOptions { LoginAttemptsPerAccount = 3 }), TimeProvider.System);
        var accepted = 0;
        Parallel.For(0, 50, _ => { if (limiter.TryAcquire("one@example.com")) Interlocked.Increment(ref accepted); });
        Assert.Equal(3, accepted);
    }
}

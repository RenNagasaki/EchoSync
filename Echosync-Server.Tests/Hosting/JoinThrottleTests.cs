using System.Net;
using Echosync.Server.Hosting;
using Echosync.Server.Tests.Sync;
using Microsoft.Extensions.Options;

namespace Echosync.Server.Tests.Hosting;

public class JoinThrottleTests
{
    private static readonly IPAddress First = IPAddress.Parse("203.0.113.1");
    private static readonly IPAddress Second = IPAddress.Parse("203.0.113.2");
    private readonly ManualClock clock = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly JoinThrottle throttle;

    public JoinThrottleTests()
    {
        throttle = new JoinThrottle(clock, Options.Create(new EchosyncServerOptions()));
    }

    [Fact]
    public void FiveFailures_LimitThatAddressOnly_ForTheRestOfTheWindow()
    {
        var limitedBefore = new List<bool>();
        for (var failure = 0; failure < 5; failure++)
        {
            limitedBefore.Add(throttle.IsLimited(First));
            throttle.RecordFailure(First);
            clock.Advance(TimeSpan.FromSeconds(10));
        }

        Assert.Equal([false, false, false, false, false], limitedBefore);
        Assert.True(throttle.IsLimited(First));
        Assert.False(throttle.IsLimited(Second));
        clock.Advance(TimeSpan.FromSeconds(9));
        Assert.True(throttle.IsLimited(First));
        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.False(throttle.IsLimited(First));
    }

    [Fact]
    public void FailuresAfterTheWindowEnded_StartANewWindow()
    {
        for (var failure = 0; failure < 4; failure++)
            throttle.RecordFailure(First);
        clock.Advance(TimeSpan.FromMinutes(1));

        throttle.RecordFailure(First);
        throttle.Prune();

        Assert.False(throttle.IsLimited(First));
        for (var failure = 0; failure < 4; failure++)
            throttle.RecordFailure(First);
        Assert.True(throttle.IsLimited(First));
    }
}

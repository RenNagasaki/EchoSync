namespace Echosync.Core.Transport;

internal static class ReconnectBackoff
{
    public const double JitterFraction = 0.2;

    private static readonly TimeSpan[] Steps =
    [
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(10),
        TimeSpan.FromSeconds(30),
    ];

    public static TimeSpan Delay(int failedAttempts, double jitterUnit)
    {
        var step = Steps[Math.Clamp(failedAttempts, 0, Steps.Length - 1)];
        var factor = 1 - JitterFraction + 2 * JitterFraction * Math.Clamp(jitterUnit, 0, 1);
        return TimeSpan.FromMilliseconds(Math.Round(step.TotalMilliseconds * factor));
    }
}

using Echosync.Server.Logging;
using Microsoft.Extensions.Logging;

namespace Echosync.Server.Tests.Hosting;

public sealed class DailyFileLoggerProviderTests : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("echosync-log-test");
    private readonly UtcClock clock = new(new DateTimeOffset(2026, 3, 1, 23, 59, 58, TimeSpan.Zero));

    [Fact]
    public void Log_AppendsToTheFileOfTheDay_AndStartsANewFileAfterMidnight()
    {
        var logDirectory = Path.Combine(directory.FullName, "Logs");
        using (var provider = new DailyFileLoggerProvider(logDirectory, clock))
        {
            var logger = provider.CreateLogger("Echosync.Test");
            logger.LogInformation("Member {MemberId} joined", "abc");
            clock.Now += TimeSpan.FromSeconds(3);
            logger.LogWarning("Join failed: {Code}", "authFailed");
        }

        Assert.Equal(
            ["2026-03-01 23:59:58.000 +00:00 [Information] Echosync.Test: Member abc joined"],
            File.ReadAllLines(Path.Combine(logDirectory, "echosync-2026-03-01.log")));
        Assert.Equal(
            ["2026-03-02 00:00:01.000 +00:00 [Warning] Echosync.Test: Join failed: authFailed"],
            File.ReadAllLines(Path.Combine(logDirectory, "echosync-2026-03-02.log")));
    }

    [Fact]
    public void Log_WhenTheDirectoryCannotBeCreated_DoesNotThrow_AndWritesOnceItCan()
    {
        var blocked = Path.Combine(directory.FullName, "blocked");
        File.WriteAllText(blocked, "a file where the log directory should be");
        using var provider = new DailyFileLoggerProvider(blocked, clock);
        var logger = provider.CreateLogger("Echosync.Test");

        logger.LogInformation("lost");
        File.Delete(blocked);
        logger.LogInformation("kept");

        Assert.Equal(
            ["2026-03-01 23:59:58.000 +00:00 [Information] Echosync.Test: kept"],
            File.ReadAllLines(Path.Combine(blocked, "echosync-2026-03-01.log")));
    }

    public void Dispose() => directory.Delete(recursive: true);

    private sealed class UtcClock(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}

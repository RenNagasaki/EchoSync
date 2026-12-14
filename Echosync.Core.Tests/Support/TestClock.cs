namespace Echosync.Core.Tests.Support;

public sealed class TestClock : TimeProvider
{
    private readonly object gate = new();
    private readonly List<TestTimer> timers = [];
    private readonly List<TimerRecord> created = [];
    private DateTimeOffset now;

    public TestClock(DateTimeOffset? start = null)
    {
        now = start ?? new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    }

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow()
    {
        lock (gate)
            return now;
    }

    public override long GetTimestamp() => GetUtcNow().UtcTicks;

    public IReadOnlyList<TimerRecord> CreatedTimers
    {
        get
        {
            lock (gate)
                return created.ToList();
        }
    }

    public int ActiveTimerCount
    {
        get
        {
            lock (gate)
                return timers.Count(t => t.DueAt is not null);
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new TestTimer(this, callback, state);
        lock (gate)
        {
            timers.Add(timer);
            created.Add(new TimerRecord(now, dueTime, period));
            Monitor.PulseAll(gate);
        }
        timer.Change(dueTime, period);
        return timer;
    }

    public void Advance(TimeSpan delta)
    {
        if (delta < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(delta));

        DateTimeOffset target;
        lock (gate)
            target = now + delta;

        while (true)
        {
            TestTimer? next;
            lock (gate)
            {
                next = timers
                    .Where(t => t.DueAt is { } due && due <= target)
                    .OrderBy(t => t.DueAt)
                    .FirstOrDefault();
                if (next is null)
                {
                    now = target;
                    return;
                }
                now = next.DueAt!.Value;
                next.Reschedule(now);
            }
            next.Fire();
        }
    }

    public async Task WaitForTimersAsync(int activeCount, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (ActiveTimerCount < activeCount)
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Expected {activeCount} active timers, found {ActiveTimerCount}.");
            await Task.Yield();
            await Task.Delay(1);
        }
    }

    private void Remove(TestTimer timer)
    {
        lock (gate)
            timers.Remove(timer);
    }

    public sealed record TimerRecord(DateTimeOffset CreatedAt, TimeSpan DueTime, TimeSpan Period);

    private sealed class TestTimer(TestClock clock, TimerCallback callback, object? state) : ITimer
    {
        private TimeSpan period = Timeout.InfiniteTimeSpan;

        public DateTimeOffset? DueAt { get; private set; }

        public bool Change(TimeSpan dueTime, TimeSpan newPeriod)
        {
            lock (clock.gate)
            {
                period = newPeriod;
                DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : clock.now + dueTime;
            }
            return true;
        }

        public void Reschedule(DateTimeOffset firedAt)
        {
            DueAt = period == Timeout.InfiniteTimeSpan || period == TimeSpan.Zero ? null : firedAt + period;
        }

        public void Fire() => callback(state);

        public void Dispose()
        {
            lock (clock.gate)
                DueAt = null;
            clock.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

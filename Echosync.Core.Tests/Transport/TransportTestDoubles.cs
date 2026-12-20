using Echosync.Core.Transport;

namespace Echosync.Core.Tests.Transport;

internal sealed class RecordingLog : ICoreLog
{
    private readonly object sync = new();
    private readonly List<string> entries = [];

    public IReadOnlyList<string> Entries
    {
        get
        {
            lock (sync)
                return entries.ToList();
        }
    }

    public void Debug(string method, string message) => Add("debug", method, message);

    public void Info(string method, string message) => Add("info", method, message);

    public void Warning(string method, string message) => Add("warning", method, message);

    public void Error(string method, string message) => Add("error", method, message);

    public Task WaitForAsync(Func<string, bool> predicate) => Polling.UntilAsync(() => Entries.Any(predicate), "a log entry");

    private void Add(string level, string method, string message)
    {
        lock (sync)
            entries.Add($"{level} {method}: {message}");
    }
}

internal sealed class FixedJitter(double unit) : IJitterSource
{
    public double NextUnit() => unit;
}

internal static class Polling
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public static async Task UntilAsync(Func<bool> condition, string what)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException($"Timed out waiting for {what}.");
            await Task.Delay(5);
        }
    }

    public static async Task<TransportEvent> NextEventAsync(this ISyncTransport transport)
    {
        TransportEvent? found = null;
        await UntilAsync(() => transport.TryDequeue(out found), "a transport event");
        return found!;
    }

    public static async Task<T> NextEventAsync<T>(this ISyncTransport transport) where T : TransportEvent =>
        Assert.IsType<T>(await transport.NextEventAsync());
}

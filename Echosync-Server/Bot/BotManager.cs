using Echosync.Server.Hosting;
using Echosync.Server.Sync;

namespace Echosync.Server.Bot;

public interface IBotManager
{
    // Returns null on success, otherwise the reason the bot could not join.
    string? Start(string channel, string password, TimeSpan delay);

    bool Stop();
}

public sealed class BotManager(ISyncEngine engine, IMemberActivityFeed feed, TimeProvider timeProvider) : IBotManager, IDisposable
{
    private readonly Lock gate = new();
    private SyncBot? active;

    public string? Start(string channel, string password, TimeSpan delay)
    {
        ArgumentNullException.ThrowIfNull(channel);
        ArgumentNullException.ThrowIfNull(password);
        lock (gate)
        {
            if (!engine.GetChannels().Any(c => c.Name == channel))
                return "channel not found";

            StopActive();
            var bot = new SyncBot(engine, feed, timeProvider, channel, delay);
            if (bot.Join(password) is { } failure)
            {
                bot.Dispose();
                return failure.Message;
            }
            active = bot;
            return null;
        }
    }

    public bool Stop()
    {
        lock (gate)
            return StopActive();
    }

    public void Dispose() => Stop();

    private bool StopActive()
    {
        if (active is null)
            return false;
        active.Dispose();
        active = null;
        return true;
    }
}

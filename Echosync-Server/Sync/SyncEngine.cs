using System.Collections.Concurrent;
using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

public sealed class SyncEngine(TimeProvider timeProvider, IPasswordHasher passwordHasher, SyncEngineOptions options) : ISyncEngine
{
    private readonly ConcurrentDictionary<string, SyncChannel> channels = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<ISyncClient, SyncMember> clients = new(ReferenceEqualityComparer.Instance);

    public JoinResult Join(ISyncClient client, JoinMessage message)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(message);

        if (!ProtocolLimits.IsValidChannel(message.Channel))
            return JoinResult.Failed(ErrorCode.InvalidChannel, "Channel names use 1-32 characters A-Z, a-z, 0-9, _ or -.");
        if (!ProtocolLimits.IsValidPassword(message.Password))
            return JoinResult.Failed(ErrorCode.AuthFailed, "Wrong password.");
        var displayName = ProtocolLimits.NormalizeDisplayName(message.DisplayName);
        while (true)
        {
            var channel = ResolveChannel(message);
            if (channel is null)
                return JoinResult.Failed(ErrorCode.AuthFailed, "Wrong password.");

            var result = clients.TryGetValue(client, out var current) && !ReferenceEquals(current.Channel, channel)
                ? SwitchChannel(client, current, channel, message, displayName)
                : JoinChannel(client, channel, message, displayName);
            if (result is not null)
                return result;
        }
    }

    private JoinResult? JoinChannel(ISyncClient client, SyncChannel channel, JoinMessage message, string displayName)
    {
        lock (channel.Gate)
        {
            if (channel.Removed)
                return null;
            var output = new OutputBuffer();
            var result = JoinLocked(client, channel, message, displayName, output);
            return result with { Outputs = output.Flush() };
        }
    }

    // Both locks are held so the old channel is left only once the target is known to still exist.
    // A fixed lock order (ordinal channel name) rules out deadlocks between two crossing switches.
    private JoinResult? SwitchChannel(ISyncClient client, SyncMember current, SyncChannel target, JoinMessage message, string displayName)
    {
        var old = current.Channel;
        var (first, second) = string.CompareOrdinal(old.Name, target.Name) <= 0 ? (old, target) : (target, old);
        lock (first.Gate)
        {
            lock (second.Gate)
            {
                if (target.Removed)
                    return null;

                var output = new OutputBuffer();
                if (!old.Removed && ReferenceEquals(current.Client, client))
                {
                    old.Leave(current, timeProvider.GetUtcNow(), output);
                    clients.TryRemove(client, out _);
                }
                var result = JoinLocked(client, target, message, displayName, output);
                return result with { Outputs = output.Flush() };
            }
        }
    }

    private JoinResult JoinLocked(ISyncClient client, SyncChannel channel, JoinMessage message, string displayName, OutputBuffer output)
    {
        var now = timeProvider.GetUtcNow();
        if (clients.TryGetValue(client, out var own) && ReferenceEquals(own.Channel, channel))
        {
            channel.Resume(own, client, displayName, now, output);
            return new JoinResult(own.Id, true, null, null, []);
        }

        var existing = message.ResumeToken is { } token ? channel.FindByResumeToken(token) : null;
        if (existing is not null)
        {
            var replaced = channel.Resume(existing, client, displayName, now, output);
            if (replaced is not null)
                clients.TryRemove(replaced, out _);
            clients[client] = existing;
            return new JoinResult(existing.Id, true, replaced, null, []);
        }

        var member = channel.AddMember(client, displayName, now, output);
        clients[client] = member;
        return new JoinResult(member.Id, false, null, null, []);
    }

    private SyncChannel? ResolveChannel(JoinMessage message)
    {
        while (true)
        {
            if (channels.TryGetValue(message.Channel, out var channel))
                return passwordHasher.Verify(message.Password, channel.PasswordHash) ? channel : null;

            var candidate = new SyncChannel(
                message.Channel,
                message.Settings ?? new ChannelSettings(SyncConstants.DefaultCutsceneSkip),
                passwordHasher.Hash(message.Password),
                timeProvider.GetUtcNow());
            if (channels.TryAdd(message.Channel, candidate))
                return candidate;
        }
    }

    public IReadOnlyList<OutboundMessage> Handle(ISyncClient client, ProtocolMessage message)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(message);

        if (!clients.TryGetValue(client, out var member))
            return [];

        var channel = member.Channel;
        lock (channel.Gate)
        {
            if (channel.Removed || !ReferenceEquals(member.Client, client))
                return [];

            var output = new OutputBuffer();
            if (message is LeaveMessage)
            {
                channel.Leave(member, timeProvider.GetUtcNow(), output);
                clients.TryRemove(client, out _);
            }
            else
            {
                channel.Handle(member, message, timeProvider.GetUtcNow(), output);
            }
            return output.Flush();
        }
    }

    public IReadOnlyList<OutboundMessage> Disconnect(ISyncClient client)
    {
        ArgumentNullException.ThrowIfNull(client);

        if (!clients.TryGetValue(client, out var member))
            return [];

        var channel = member.Channel;
        lock (channel.Gate)
        {
            if (channel.Removed || !ReferenceEquals(member.Client, client))
                return [];

            var output = new OutputBuffer();
            channel.Disconnect(member, timeProvider.GetUtcNow(), output);
            clients.TryRemove(client, out _);
            return output.Flush();
        }
    }

    public IReadOnlyList<OutboundMessage> Tick()
    {
        var outputs = new List<OutboundMessage>();
        foreach (var channel in channels.Values)
        {
            lock (channel.Gate)
            {
                if (channel.Removed)
                    continue;

                var now = timeProvider.GetUtcNow();
                var output = new OutputBuffer();
                channel.Tick(now, output);
                outputs.AddRange(output.Flush());

                if (channel.ShouldBeRemoved(now, options.EmptyChannelRemovalDelay))
                {
                    foreach (var member in channel.MarkRemoved())
                    {
                        if (member.Client is { } client)
                            clients.TryRemove(client, out _);
                    }
                    channels.TryRemove(new KeyValuePair<string, SyncChannel>(channel.Name, channel));
                }
            }
        }
        return outputs;
    }

    public IReadOnlyList<ChannelSummary> GetChannels()
    {
        var summaries = new List<ChannelSummary>();
        foreach (var channel in channels.Values)
        {
            lock (channel.Gate)
            {
                if (!channel.Removed)
                {
                    summaries.Add(new ChannelSummary(
                        channel.Name,
                        channel.Settings,
                        channel.Members.Count,
                        channel.Members.Count(m => m.Connected)));
                }
            }
        }
        return summaries.OrderBy(s => s.Name, StringComparer.Ordinal).ToList();
    }
}

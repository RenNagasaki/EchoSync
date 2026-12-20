using System.Threading.Channels;
using Echosync.Data.Protocol;
using Echosync.Server.Hosting;
using Echosync.Server.Sync;

namespace Echosync.Server.Bot;

// In-process test member: follows the first real member in a dialogue and repeats its dialogue messages after a delay.
public sealed class SyncBot : ISyncClient, IDisposable
{
    public const string DisplayName = "Bot";
    private const float PositionOffset = 0.5f;

    private readonly ISyncEngine engine;
    private readonly IMemberActivityFeed feed;
    private readonly TimeProvider timeProvider;
    private readonly string channel;
    private readonly TimeSpan delay;
    private readonly Channel<ScheduledMessage> work = Channel.CreateUnbounded<ScheduledMessage>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource stop = new();
    private readonly Lock gate = new();
    private readonly Dictionary<string, LocationMessage> locations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DialogueEnterMessage> dialogues = new(StringComparer.Ordinal);
    private string? targetId;
    private Task? loop;

    public SyncBot(ISyncEngine engine, IMemberActivityFeed feed, TimeProvider timeProvider, string channel, TimeSpan delay)
    {
        this.engine = engine;
        this.feed = feed;
        this.timeProvider = timeProvider;
        this.channel = channel;
        this.delay = delay;
    }

    public string? MemberId { get; private set; }

    public ErrorMessage? Join(string password)
    {
        var result = engine.Join(this, new JoinMessage(channel, password, DisplayName));
        if (result.Failure is { } failure)
            return failure;

        MemberId = result.MemberId;
        feed.MessageHandled += OnMessageHandled;
        feed.MemberGone += OnMemberGone;
        loop = ProcessAsync(stop.Token);
        return null;
    }

    public void Enqueue(ProtocolMessage message)
    {
    }

    public void Dispose()
    {
        feed.MessageHandled -= OnMessageHandled;
        feed.MemberGone -= OnMemberGone;
        work.Writer.TryComplete();
        stop.Cancel();
        if (MemberId is not null)
            engine.Handle(this, new LeaveMessage());
        if (loop is null)
            stop.Dispose();
        else
            loop.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
    }

    private void OnMessageHandled(object? sender, MemberMessageEventArgs e)
    {
        if (e.Channel != channel)
            return;

        lock (gate)
        {
            switch (e.Message)
            {
                case LocationMessage location:
                    locations[e.MemberId] = location;
                    break;
                case DialogueEnterMessage enter:
                    dialogues[e.MemberId] = enter;
                    break;
                case DialogueExitMessage:
                    dialogues.Remove(e.MemberId);
                    break;
            }

            if (targetId is null && e.Message is DialogueEnterMessage or LineMessage)
                SelectTarget(e.MemberId, e.Message);
            if (e.MemberId != targetId)
                return;

            switch (e.Message)
            {
                case LocationMessage location:
                    Schedule(Beside(location));
                    break;
                case DialogueEnterMessage or LineMessage or ReadyMessage or SkipPromptMessage or CutsceneMessage:
                    Schedule(e.Message);
                    break;
                case DialogueExitMessage:
                    Schedule(e.Message);
                    targetId = null;
                    break;
            }
        }
    }

    private void OnMemberGone(object? sender, MemberGoneEventArgs e)
    {
        if (e.Channel != channel)
            return;

        lock (gate)
        {
            locations.Remove(e.MemberId);
            dialogues.Remove(e.MemberId);
            if (e.MemberId != targetId)
                return;
            targetId = null;
            Schedule(new DialogueExitMessage());
        }
    }

    private void SelectTarget(string memberId, ProtocolMessage trigger)
    {
        targetId = memberId;
        if (locations.TryGetValue(memberId, out var location))
            Schedule(Beside(location));
        if (trigger is not DialogueEnterMessage && dialogues.TryGetValue(memberId, out var dialogue))
            Schedule(dialogue);
    }

    private static LocationMessage Beside(LocationMessage location) => location with { X = location.X + PositionOffset };

    private void Schedule(ProtocolMessage message) =>
        work.Writer.TryWrite(new ScheduledMessage(timeProvider.GetUtcNow() + delay, message));

    private async Task ProcessAsync(CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var item in work.Reader.ReadAllAsync(cancellationToken))
            {
                var wait = item.Due - timeProvider.GetUtcNow();
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, timeProvider, cancellationToken);
                engine.Handle(this, item.Message);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private sealed record ScheduledMessage(DateTimeOffset Due, ProtocolMessage Message);
}

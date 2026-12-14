#if DEBUG
using Echosync.Core.Identity;
using Echosync.Core.Sync;
using Echosync.Core.Transport;

namespace Echosync.Core.Debugging;

public enum FakeMemberPhase
{
    Stopped,
    WaitingForDialogue,
    Mirroring,
    Dropped,
}

public interface IFakeMember
{
    FakeMemberPhase Phase { get; }

    SyncClientState State { get; }

    // English only: the debug section is exempt from localization.
    string StatusText { get; }

    void Start(ChannelOptions options);

    AdvanceDecision Ready();

    bool Continue();

    void Drop();

    void Leave();
}

public sealed class FakeMember : IFakeMember
{
    public const string DisplayName = "Fake member";

    private readonly Func<ISyncTransport> transportFactory;
    private readonly ILineIdentity identity;
    private readonly TimeProvider time;
    private readonly ICoreLog log;

    private SyncClient? client;
    private LocationSnapshot? lastLocation;

    public FakeMember(Func<ISyncTransport> transportFactory, ILineIdentity identity, TimeProvider time, ICoreLog log)
    {
        this.transportFactory = transportFactory;
        this.identity = identity;
        this.time = time;
        this.log = log;
    }

    public FakeMemberPhase Phase { get; private set; } = FakeMemberPhase.Stopped;

    public SyncClientState State => client?.State ?? SyncClientState.Initial;

    public bool IsStarted => Phase is FakeMemberPhase.WaitingForDialogue or FakeMemberPhase.Mirroring;

    public string StatusText => Phase switch
    {
        FakeMemberPhase.WaitingForDialogue => $"Waiting for the next dialogue ({State.Status})",
        FakeMemberPhase.Mirroring => State.CurrentPosition is { } position
            ? $"Mirroring ({State.Status}, line {position.LineIndex}, {(State.Holding ? "ready" : "not ready")})"
            : $"Mirroring ({State.Status}, no line)",
        FakeMemberPhase.Dropped => "Dropped: stays in the channel as a disconnected member",
        _ => "Stopped",
    };

    public void Start(ChannelOptions options)
    {
        if (IsStarted)
            return;

        client = new SyncClient(transportFactory(), identity, time, log);
        Phase = FakeMemberPhase.WaitingForDialogue;
        client.Connect(options with { DisplayName = DisplayName });
        if (lastLocation is not null)
            client.UpdateLocation(lastLocation);
        log.Info(nameof(Start), $"fake member started channel={options.Channel}");
    }

    public AdvanceDecision Ready() => client?.RequestAdvance() ?? AdvanceDecision.Proceed;

    public bool Continue() => client?.ContinueWithoutWaiting() ?? false;

    public void Drop()
    {
        if (!IsStarted)
            return;

        client!.Dispose();
        client = null;
        Phase = FakeMemberPhase.Dropped;
        log.Info(nameof(Drop), "fake member dropped without leave");
    }

    public void Leave()
    {
        if (!IsStarted)
            return;

        client!.Disconnect();
        client.Dispose();
        client = null;
        Phase = FakeMemberPhase.Stopped;
        log.Info(nameof(Leave), "fake member left");
    }

    internal void Pump() => client?.Pump();

    internal void MirrorLocation(LocationSnapshot? location)
    {
        lastLocation = location;
        if (IsStarted)
            client!.UpdateLocation(location);
    }

    internal void MirrorEnter(DialogueInfo dialogue)
    {
        if (!IsStarted)
            return;

        Phase = FakeMemberPhase.Mirroring;
        client!.EnterDialogue(dialogue);
    }

    internal void MirrorLine(LineInput line)
    {
        if (Phase == FakeMemberPhase.Mirroring)
            client!.ShowLine(line);
    }

    internal void MirrorExit()
    {
        if (Phase == FakeMemberPhase.Mirroring)
            client!.ExitDialogue();
    }
}
#endif

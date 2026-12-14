#if DEBUG
using Echosync.Core.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Debugging;

public sealed class MirroringSyncClient : ISyncClient
{
    private readonly ISyncClient inner;
    private readonly FakeMember fake;

    private ChannelOptions? connected;

    public MirroringSyncClient(ISyncClient inner, FakeMember fake)
    {
        this.inner = inner;
        this.fake = fake;
    }

    public SyncClientState State => inner.State;

    public event Action? StateChanged
    {
        add => inner.StateChanged += value;
        remove => inner.StateChanged -= value;
    }

    public event Action<LinePosition>? AdvanceReleased
    {
        add => inner.AdvanceReleased += value;
        remove => inner.AdvanceReleased -= value;
    }

    // Options the real client rejects locally change nothing there, so they must not end the fake member either.
    public void Connect(ChannelOptions options)
    {
        if (ProtocolLimits.IsValidChannel(options.Channel) && ProtocolLimits.IsValidPassword(options.Password))
        {
            if (connected is { } previous
                && (!string.Equals(previous.ServerUrl, options.ServerUrl, StringComparison.Ordinal)
                    || !string.Equals(previous.Channel, options.Channel, StringComparison.Ordinal)))
                fake.Leave();
            connected = options;
        }

        inner.Connect(options);
    }

    public void Disconnect()
    {
        connected = null;
        fake.Leave();
        inner.Disconnect();
    }

    public void Pump()
    {
        inner.Pump();
        fake.Pump();
    }

    public void UpdateLocation(LocationSnapshot? location)
    {
        inner.UpdateLocation(location);
        fake.MirrorLocation(location);
    }

    public void EnterDialogue(DialogueInfo dialogue)
    {
        inner.EnterDialogue(dialogue);
        fake.MirrorEnter(dialogue);
    }

    public int ShowLine(LineInput line)
    {
        var index = inner.ShowLine(line);
        fake.MirrorLine(line);
        return index;
    }

    public AdvanceDecision RequestAdvance() => inner.RequestAdvance();

    public void CancelHold() => inner.CancelHold();

    public bool ContinueWithoutWaiting() => inner.ContinueWithoutWaiting();

    public void ExitDialogue()
    {
        inner.ExitDialogue();
        fake.MirrorExit();
    }

    public void Dispose()
    {
        connected = null;
        fake.Leave();
        inner.Dispose();
    }
}
#endif

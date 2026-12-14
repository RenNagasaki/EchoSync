#if DEBUG
using Echosync.Core.Debugging;
using Echosync.Core.Presentation;
using Echosync.Core.Sync;
using Echosync.Core.Tests.Presentation;
using Echosync.Core.Tests.Support;
using Echosync.Core.Tests.Sync;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Debugging;

public class FakeMemberTests : IDisposable
{
    private readonly SyncClientHarness real = new();
    private readonly List<FakeTransport> fakeTransports = [];
    private readonly FakeMember fake;
    private readonly MirroringSyncClient client;

    public FakeMemberTests()
    {
        fake = new FakeMember(
            () =>
            {
                var transport = new FakeTransport();
                fakeTransports.Add(transport);
                return transport;
            },
            new StubLineIdentity(),
            real.Clock,
            real.Log);
        client = new MirroringSyncClient(real.Client, fake);
    }

    private FakeTransport FakeTransport => fakeTransports[^1];

    private List<ProtocolMessage> FakeSent => FakeTransport.Sent;

    private JoinMessage ExpectedFakeJoin(string channel = "my-group_1") =>
        new(channel, SyncClientHarness.Password, FakeMember.DisplayName, new ChannelSettings(CutsceneSkipMode.Free));

    private void ConnectReal(string channel = "my-group_1")
    {
        client.Connect(real.Options(channel));
        real.Transport.Connected();
        client.Pump();
        real.Transport.Receive(SyncClientHarness.Joined(channel));
        client.Pump();
    }

    private void StartFake(string channel = "my-group_1")
    {
        fake.Start(real.Options(channel));
        FakeTransport.Connected();
        client.Pump();
        FakeTransport.Receive(new JoinedMessage(channel, "m-fake", "tok-fake", false, new ChannelSettings(CutsceneSkipMode.Free)));
        client.Pump();
    }

    private void ClearAllSent()
    {
        real.ClearSent();
        foreach (var transport in fakeTransports)
            transport.Sent.Clear();
    }

    private void ShowTalk(string text) => client.ShowLine(new LineInput(LineKind.Line, [text], []));

    [Fact]
    public void Start_JoinsWithFakeDisplayName_AndWaitsForTheNextDialogue()
    {
        ConnectReal();

        StartFake();

        Assert.Single(fakeTransports);
        Assert.Equal([SyncClientHarness.ServerUrl], FakeTransport.StartedUrls);
        Assert.Equal(ExpectedFakeJoin(), FakeSent[0]);
        Assert.Equal(FakeMemberPhase.WaitingForDialogue, fake.Phase);
        Assert.Equal(SyncConnectionStatus.Joined, fake.State.Status);
        Assert.Equal("Waiting for the next dialogue (Joined)", fake.StatusText);
    }

    [Fact]
    public void Mirrors_LocationEnterAndLine_WithTheSameMessagesAsTheRealClient()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();

        client.UpdateLocation(SyncClientHarness.Here);
        client.EnterDialogue(SyncClientHarness.Dialogue);
        ShowTalk("hello");

        ProtocolMessage[] expected =
        [
            new LocationMessage(40, 132, 1, 10f, 0f, 20f),
            new DialogueEnterMessage("npc:1003", "event:66045", "de"),
            new LineMessage(0, LineKind.Line, "H:hello"),
        ];
        Assert.Equal(expected, real.Sent);
        Assert.Equal(expected, FakeSent);
        Assert.Equal(FakeMemberPhase.Mirroring, fake.Phase);
        Assert.Equal(new LinePosition(0, LineKind.Line), fake.State.CurrentPosition);
    }

    [Fact]
    public void Start_UsesTheLastKnownLocation()
    {
        ConnectReal();
        client.UpdateLocation(SyncClientHarness.Here);

        StartFake();

        Assert.Contains(new LocationMessage(40, 132, 1, 10f, 0f, 20f), FakeSent);
    }

    [Fact]
    public void StartMidDialogue_SendsNoLineUntilTheNextEnter()
    {
        ConnectReal();
        client.EnterDialogue(SyncClientHarness.Dialogue);
        ShowTalk("first");
        StartFake();
        ClearAllSent();

        ShowTalk("second");
        client.ExitDialogue();

        Assert.Empty(FakeSent);
        Assert.Equal(FakeMemberPhase.WaitingForDialogue, fake.Phase);

        client.EnterDialogue(SyncClientHarness.Dialogue);
        ShowTalk("third");

        Assert.Equal(
            [new DialogueEnterMessage("npc:1003", "event:66045", "de"), new LineMessage(0, LineKind.Line, "H:third")],
            FakeSent);
    }

    [Fact]
    public void StartTwice_JoinsOnce()
    {
        ConnectReal();
        StartFake();

        fake.Start(real.Options());
        client.Pump();

        Assert.Single(fakeTransports);
        Assert.Single(FakeSent.OfType<JoinMessage>());
    }

    [Fact]
    public void Ready_SendsReadyForItsLine()
    {
        ConnectReal();
        StartFake();
        client.EnterDialogue(SyncClientHarness.Dialogue);
        ShowTalk("a");
        ShowTalk("b");
        ClearAllSent();

        var decision = fake.Ready();

        Assert.Equal(AdvanceDecision.Hold, decision);
        Assert.Equal([new ReadyMessage(1, LineKind.Line)], FakeSent);
        Assert.Empty(real.Sent);
        Assert.False(real.Client.State.Holding);
    }

    [Fact]
    public void Continue_SendsContinueForItsHeldLine()
    {
        ConnectReal();
        StartFake();
        client.EnterDialogue(SyncClientHarness.Dialogue);
        ShowTalk("a");
        fake.Ready();
        ClearAllSent();

        Assert.True(fake.Continue());

        Assert.Equal([new ContinueWithoutWaitingMessage(0, LineKind.Line)], FakeSent);
    }

    [Fact]
    public void Drop_SendsNoLeave_DisposesTransport_StatusSaysSo()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();
        var dropped = FakeTransport;

        fake.Drop();

        Assert.Empty(dropped.Sent);
        Assert.True(dropped.Disposed);
        Assert.Equal(FakeMemberPhase.Dropped, fake.Phase);
        Assert.Equal("Dropped: stays in the channel as a disconnected member", fake.StatusText);
    }

    [Fact]
    public void Leave_SendsLeave()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();
        var left = FakeTransport;

        fake.Leave();

        Assert.Equal([new LeaveMessage()], left.Sent);
        Assert.True(left.Disposed);
        Assert.Equal(FakeMemberPhase.Stopped, fake.Phase);
    }

    [Fact]
    public void WrapperDispose_FakeLeaves()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();

        client.Dispose();

        Assert.Equal([new LeaveMessage()], FakeSent);
        Assert.Equal(FakeMemberPhase.Stopped, fake.Phase);
    }

    [Fact]
    public void WrapperDisconnect_FakeLeaves()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();

        client.Disconnect();

        Assert.Equal([new LeaveMessage()], FakeSent);
        Assert.Equal([new LeaveMessage()], real.Sent);
    }

    [Fact]
    public void RealChannelSwitch_FakeLeaves()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();

        client.Connect(real.Options("other-chan"));

        Assert.Equal([new LeaveMessage()], FakeSent);
        Assert.Equal(FakeMemberPhase.Stopped, fake.Phase);
        Assert.Equal([real.ExpectedJoin("other-chan")], real.Sent);
    }

    [Fact]
    public void RealServerChange_FakeLeaves()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();

        client.Connect(real.Options(serverUrl: "wss://other.example.org"));

        Assert.Equal([new LeaveMessage()], FakeSent);
    }

    [Fact]
    public void SameChannelConnect_KeepsTheFakeMember()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();

        client.Connect(real.Options() with { DisplayName = "Other name" });

        Assert.Empty(FakeSent);
        Assert.Equal(FakeMemberPhase.WaitingForDialogue, fake.Phase);
    }

    [Fact]
    public void LocallyRejectedConnect_KeepsTheFakeMember()
    {
        ConnectReal();
        StartFake();
        ClearAllSent();

        client.Connect(real.Options("bad channel!"));

        Assert.Empty(FakeSent);
        Assert.Equal(FakeMemberPhase.WaitingForDialogue, fake.Phase);
    }

    [Fact]
    public void RejoiningApply_FakeLeaves_ThenStartJoinsAgain()
    {
        var store = new InMemorySettingsStore(new ConnectionSettings(
            SyncClientHarness.ServerUrl, "my-group_1", SyncClientHarness.Password, SyncClientHarness.DisplayName, CutsceneSkipMode.Free));
        var editor = new ConnectionSettingsEditor(store, client);
        ConnectReal();
        StartFake();
        ClearAllSent();
        var first = FakeTransport;

        editor.SetDisplayName("New name");
        editor.Apply();

        Assert.Equal([new LeaveMessage()], first.Sent);
        Assert.Equal(FakeMemberPhase.Stopped, fake.Phase);

        StartFake();

        Assert.Equal(2, fakeTransports.Count);
        Assert.Equal(ExpectedFakeJoin(), FakeSent[0]);
    }

    [Fact]
    public void StartAfterDrop_JoinsANewFakeMember()
    {
        ConnectReal();
        StartFake();
        fake.Drop();

        StartFake();

        Assert.Equal(2, fakeTransports.Count);
        Assert.Equal(ExpectedFakeJoin(), FakeSent[0]);
        Assert.Equal(FakeMemberPhase.WaitingForDialogue, fake.Phase);
    }

    [Fact]
    public void WrapperExposesTheRealClientsStateAndEvents()
    {
        var changes = 0;
        client.StateChanged += () => changes++;

        ConnectReal();
        StartFake();

        Assert.Same(real.Client.State, client.State);
        Assert.Equal("m-1", client.State.MemberId);
        Assert.Equal(3, changes);
    }

    public void Dispose() => client.Dispose();
}
#endif

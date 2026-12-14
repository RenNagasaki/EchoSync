using Echosync.Core.Identity;
using Echosync.Core.Sync;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

internal sealed class IntegrationClient : IDisposable
{
    public const string NpcKey = "npc:1001";
    public const string EventKey = "event:65537";

    private readonly RecordingTransport transport;
    private readonly List<LinePosition> releases = [];

    public IntegrationClient(
        string firstName, LocationSnapshot location, IWebSocketConnector connector, Func<SyncClient, ISyncClient>? wrap = null)
    {
        FirstName = firstName;
        Character = new LocalCharacterName($"{firstName} Tester");
        var log = new SilentLog();
        transport = CreateTransport(connector);
        var client = new SyncClient(transport, new LineIdentity(), TimeProvider.System, log);
        Client = wrap is null ? client : wrap(client);
        Client.AdvanceReleased += position => releases.Add(position);
        Client.UpdateLocation(location);
    }

    public static RecordingTransport CreateTransport(IWebSocketConnector connector) =>
        new(new WebSocketSyncTransport(
            new ProtocolCodec(), TimeProvider.System, new RandomJitterSource(), connector, new SilentLog(), "1.0.0.0"));

    public string FirstName { get; }

    public LocalCharacterName Character { get; }

    public ISyncClient Client { get; }

    public SyncClientState State => Client.State;

    public string MemberId => State.MemberId ?? throw new InvalidOperationException($"{FirstName} has not joined.");

    public IReadOnlyList<LinePosition> Releases => releases;

    public IReadOnlyList<ProtocolMessage> Received => transport.Received;

    public IReadOnlyList<string> OwnGroupMemberIds =>
        State.OwnGroup?.Members.Select(m => m.MemberId).Order(StringComparer.Ordinal).ToList() ?? [];

    public void Connect(string serverUrl, string channel, CutsceneSkipMode skip) =>
        Client.Connect(new ChannelOptions(serverUrl, channel, "pw", FirstName, skip));

    public void Enter() => Client.EnterDialogue(new DialogueInfo(NpcKey, EventKey, "en", Character));

    public int Talk(string text, IReadOnlyList<LineCandidate>? candidates = null) =>
        Client.ShowLine(new LineInput(LineKind.Line, [text], candidates ?? []));

    public int Choice(IReadOnlyList<string> options, IReadOnlyList<LineCandidate>? candidates = null) =>
        Client.ShowLine(new LineInput(LineKind.Choice, options, candidates ?? []));

    public int Skip() => Client.ShowLine(new LineInput(LineKind.Skip, [], []));

    public int CountGroupStates(LinePosition position) =>
        Received.OfType<GroupStateMessage>().Count(m => m.LineIndex == position.LineIndex && m.Kind == position.Kind);

    public void Dispose() => Client.Dispose();
}

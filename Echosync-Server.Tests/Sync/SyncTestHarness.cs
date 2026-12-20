using Echosync.Data.Protocol;
using Echosync.Server.Sync;

namespace Echosync.Server.Tests.Sync;

internal sealed class ManualClock(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; private set; } = start;

    public override DateTimeOffset GetUtcNow() => Now;

    public void Advance(TimeSpan by) => Now += by;
}

internal sealed class RecordingClient : ISyncClient
{
    public List<ProtocolMessage> Received { get; } = [];

    public void Enqueue(ProtocolMessage message) => Received.Add(message);
}

internal sealed class SyncTestHarness
{
    public static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public static readonly long StartMs = Start.ToUnixTimeMilliseconds();

    private readonly Dictionary<string, string> aliasById = new();
    private readonly Dictionary<string, RecordingClient> clientByAlias = new();
    private readonly Dictionary<string, string> tokenByAlias = new();

    public SyncTestHarness(SyncEngineOptions? options = null, IPasswordHasher? passwordHasher = null)
    {
        Engine = new SyncEngine(Clock, passwordHasher ?? new Pbkdf2PasswordHasher(iterations: 1), options ?? new SyncEngineOptions());
    }

    public ManualClock Clock { get; } = new(Start);
    public SyncEngine Engine { get; }

    public RecordingClient Client(string alias) => clientByAlias[alias];

    public string Token(string alias) => tokenByAlias[alias];

    public string Id(string alias) => aliasById.Single(p => p.Value == alias).Key;

    public JoinResult Join(string alias, string channel = "room", string password = "pw",
        CutsceneSkipMode? skip = null, string? resumeToken = null, string? displayName = null)
    {
        var client = new RecordingClient();
        var settings = skip is { } mode ? new ChannelSettings(mode) : null;
        var result = Engine.Join(client, new JoinMessage(channel, password, displayName ?? alias, settings, resumeToken));
        if (result.Succeeded)
        {
            aliasById[result.MemberId!] = alias;
            clientByAlias[alias] = client;
            if (!result.Resumed)
                tokenByAlias[alias] = ((JoinedMessage)result.Outputs[0].Message).ResumeToken;
        }
        return result;
    }

    public IReadOnlyList<OutboundMessage> Send(string alias, ProtocolMessage message) =>
        Engine.Handle(clientByAlias[alias], message);

    public IReadOnlyList<OutboundMessage> Location(string alias, float x, float y = 0, float z = 0,
        uint world = 1, uint territory = 100, uint instance = 0) =>
        Send(alias, new LocationMessage(world, territory, instance, x, y, z));

    public IReadOnlyList<OutboundMessage> Enter(string alias, string npc = "npc:1", string eventKey = "event:1",
        string language = "en") =>
        Send(alias, new DialogueEnterMessage(npc, eventKey, language));

    public IReadOnlyList<OutboundMessage> Line(string alias, int index, LineKind kind = LineKind.Line, string hash = "h",
        string? lineKey = null) =>
        Send(alias, new LineMessage(index, kind, hash, lineKey));

    public IReadOnlyList<OutboundMessage> Ready(string alias, int index, LineKind kind = LineKind.Line) =>
        Send(alias, new ReadyMessage(index, kind));

    public IReadOnlyList<OutboundMessage> Continue(string alias, int index, LineKind kind = LineKind.Line) =>
        Send(alias, new ContinueWithoutWaitingMessage(index, kind));

    public IReadOnlyList<OutboundMessage> SkipPrompt(string alias, bool open = true) =>
        Send(alias, new SkipPromptMessage(open));

    public IReadOnlyList<OutboundMessage> Cutscene(string alias, bool active = true) =>
        Send(alias, new CutsceneMessage(active));

    public IReadOnlyList<OutboundMessage> Tick() => Engine.Tick();

    public void JoinAll(params string[] aliases)
    {
        foreach (var alias in aliases)
            Assert.True(Join(alias).Succeeded);
    }

    public void PlaceInDialogue(string alias, int line, float x = 0, uint world = 1, uint territory = 100,
        uint instance = 0, string npc = "npc:1", string eventKey = "event:1", string language = "en",
        string hash = "h", LineKind kind = LineKind.Line, string? lineKey = null)
    {
        Location(alias, x, world: world, territory: territory, instance: instance);
        Enter(alias, npc, eventKey, language);
        Line(alias, line, kind, hash, lineKey);
    }

    public string[] Describe(IEnumerable<OutboundMessage> outputs) => outputs.Select(Describe).ToArray();

    public string[] Releases(IEnumerable<OutboundMessage> outputs) =>
        Describe(outputs.Where(o => o.Message is ReleaseMessage));

    public string Describe(OutboundMessage output) => $"{Alias(output.MemberId)} " + output.Message switch
    {
        ReleaseMessage r => $"release {r.LineIndex} {r.Kind}",
        GroupStateMessage g => $"groupState {g.LineIndex} {g.Kind} ["
                               + string.Join(" ", g.Members.Select(m => $"{Alias(m.MemberId)}:{(m.Ready ? "R" : "-")}{(m.Connected ? "C" : "D")}"))
                               + $"] nearby={g.NearbyCount} hold={(g.HoldUntil is { } h ? (h - StartMs).ToString() : "none")}",
        MembersMessage m => "members [" + string.Join(" ", m.Members.Select(i => $"{Alias(i.MemberId)}:{i.DisplayName}:{(i.Connected ? "C" : "D")}")) + "]",
        JoinedMessage j => $"joined {j.Channel} {Alias(j.MemberId)} resumed={j.Resumed} skip={j.Settings.CutsceneSkip}",
        ErrorMessage e => $"error {e.Code}" + (e.Kind is { } kind ? $" {kind}" : ""),
        _ => output.Message.GetType().Name,
    };

    private string Alias(string memberId) => aliasById.TryGetValue(memberId, out var alias) ? alias : memberId;
}

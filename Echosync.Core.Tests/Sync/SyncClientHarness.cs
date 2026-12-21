using Echosync.Core.Identity;
using Echosync.Core.Identity.Cutscene;
using Echosync.Core.Sync;
using Echosync.Core.Tests.Support;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Sync;

// Readable stand-in for the real line identity: hashes and keys are plain strings the tests can spell out.
internal sealed class StubLineIdentity : ILineIdentity
{
    public string Normalize(string text, LocalCharacterName name) => text.Trim();

    public string TextHash(LineKind kind, IReadOnlyList<string> normalizedTexts) =>
        kind == LineKind.Skip ? string.Empty : "H:" + string.Join("|", normalizedTexts);

    public string? ResolveRowKey(IReadOnlyList<string> displayedTexts, IReadOnlyList<LineCandidate> candidates, LocalCharacterName name)
    {
        var keys = new List<string>();
        foreach (var text in displayedTexts)
        {
            var match = candidates.SingleOrDefault(c => c.Text == text.Trim());
            if (match is null)
                return null;
            keys.Add(match.RowKey);
        }
        return keys.Count == 0 ? null : string.Join("\n", keys);
    }

    public string LineKey(string rowKey, int occurrence) => $"K:{rowKey}#{occurrence}";
}

internal sealed class RecordingLog : ICoreLog
{
    public List<string> Lines { get; } = [];

    public void Debug(string method, string message) => Lines.Add($"DEBUG {method}: {message}");

    public void Info(string method, string message) => Lines.Add($"INFO {method}: {message}");

    public void Warning(string method, string message) => Lines.Add($"WARNING {method}: {message}");

    public void Error(string method, string message) => Lines.Add($"ERROR {method}: {message}");
}

internal sealed class SyncClientHarness : IDisposable
{
    public const string ServerUrl = "wss://sync.example.org";
    public const string Password = "pass-word-1";
    public const string DisplayName = "Alice Example";

    public static readonly LocalCharacterName Character = new("Alice Example");
    public static readonly DialogueInfo Dialogue = new("npc:1003", "event:66045", "de", Character);
    public static readonly LocationSnapshot Here = new(40, 132, 1, 10f, 0f, 20f);

    public SyncClientHarness(
        CutsceneSkipMode skipMode = CutsceneSkipMode.Free, ICutsceneRowKeyResolver? cutsceneRowKeys = null)
    {
        SkipMode = skipMode;
        Client = new SyncClient(
            Transport, new StubLineIdentity(), cutsceneRowKeys ?? NoCutsceneRowKeys.Instance, Clock, Log);
        Client.AdvanceReleased += position => Released.Add(position);
    }

    public CutsceneSkipMode SkipMode { get; }

    public TestClock Clock { get; } = new();

    public FakeTransport Transport { get; } = new();

    public RecordingLog Log { get; } = new();

    public SyncClient Client { get; }

    public List<LinePosition> Released { get; } = [];

    public List<ProtocolMessage> Sent => Transport.Sent;

    public ChannelOptions Options(string channel = "my-group_1", string serverUrl = ServerUrl) =>
        new(serverUrl, channel, Password, DisplayName, SkipMode);

    public JoinMessage ExpectedJoin(string channel = "my-group_1", string? resumeToken = null) =>
        new(channel, Password, DisplayName, new ChannelSettings(SkipMode), resumeToken);

    public static JoinedMessage Joined(string channel = "my-group_1", string token = "tok-1", bool resumed = false,
        CutsceneSkipMode skip = CutsceneSkipMode.Free) =>
        new(channel, "m-1", token, resumed, new ChannelSettings(skip));

    public void ConnectAndJoin(string channel = "my-group_1", string token = "tok-1")
    {
        Client.Connect(Options(channel));
        Transport.Connected();
        Client.Pump();
        Transport.Receive(Joined(channel, token, skip: SkipMode));
        Client.Pump();
    }

    public void Receive(ProtocolMessage message)
    {
        Transport.Receive(message);
        Client.Pump();
    }

    public int ShowTalk(string text, params LineCandidate[] candidates) =>
        Client.ShowLine(new LineInput(LineKind.Line, [text], candidates));

    public void ClearSent() => Transport.Sent.Clear();

    public void Dispose() => Client.Dispose();
}

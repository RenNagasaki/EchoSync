using Echosync.Core.Identity;
using Echosync.Core.Transport;
using Echosync.Data.Protocol;

namespace Echosync.Core.Sync;

public sealed class SyncClient : ISyncClient
{
    private readonly ISyncTransport transport;
    private readonly ILineIdentity identity;
    private readonly TimeProvider time;
    private readonly ICoreLog log;
    private readonly LineOccurrenceTracker occurrences = new();

    private ChannelOptions? options;
    private ChannelOptions? pendingConnect;
    private bool transportStarted;
    private bool transportConnected;
    private bool joined;
    private bool memberOnServer;
    private bool leaving;
    private DateTimeOffset? leaveDeadline;
    private DateTimeOffset? joinRetryAt;
    private string? resumeToken;
    private string? resumeChannel;

    private SyncConnectionStatus status = SyncConnectionStatus.Disconnected;
    private SyncError? lastError;
    private string? channel;
    private string? memberId;
    private ChannelSettings? settings;
    private IReadOnlyList<MemberInfo> members = [];
    private GroupSummary? ownGroup;

    private LocationSnapshot? location;
    private LocationSnapshot? lastSentLocation;
    private DateTimeOffset? lastLocationSentAt;

    private DialogueInfo? dialogue;
    private int nextLineIndex;
    private LineMessage? currentLine;
    private bool freeSkipShown;

    private bool holding;
    private LinePosition? heldPosition;
    private LinePosition? releasedPosition;
    private int holdResyncs;

    private bool disposed;

    public SyncClient(ISyncTransport transport, ILineIdentity identity, TimeProvider time, ICoreLog log)
    {
        this.transport = transport;
        this.identity = identity;
        this.time = time;
        this.log = log;
    }

    public SyncClientState State { get; private set; } = SyncClientState.Initial;

    public event Action? StateChanged;

    public event Action<LinePosition>? AdvanceReleased;

    private DateTimeOffset Now => time.GetUtcNow();

    private CutsceneSkipMode SkipMode => settings?.CutsceneSkip ?? options?.CutsceneSkip ?? CutsceneSkipMode.Free;

    public void Connect(ChannelOptions channelOptions)
    {
        if (disposed)
            return;

        if (!ProtocolLimits.IsValidChannel(channelOptions.Channel))
        {
            RejectOptions(ErrorCode.InvalidChannel, "Channel name must be 1-32 characters of A-Z, a-z, 0-9, _ or -.");
            return;
        }

        if (!ProtocolLimits.IsValidPassword(channelOptions.Password))
        {
            RejectOptions(ErrorCode.AuthFailed, "Password must be 1-64 characters.");
            return;
        }

        if (leaving)
        {
            pendingConnect = channelOptions;
        }
        else if (!transportStarted)
        {
            StartConnection(channelOptions);
        }
        else if (options is { } current && !string.Equals(current.ServerUrl, channelOptions.ServerUrl, StringComparison.Ordinal))
        {
            Disconnect();
            if (leaving)
                pendingConnect = channelOptions;
            else
                StartConnection(channelOptions);
        }
        else
        {
            var switching = !string.Equals(options?.Channel, channelOptions.Channel, StringComparison.Ordinal);
            options = channelOptions;
            if (switching && transportConnected)
                SwitchChannel();
        }

        Publish();
    }

    public void Disconnect()
    {
        if (disposed)
            return;

        pendingConnect = null;
        FailOpen();
        options = null;
        joinRetryAt = null;

        if (!leaving)
        {
            if (memberOnServer && transportConnected)
            {
                transport.Send(new LeaveMessage());
                log.Info(nameof(Disconnect), $"leave channel={channel}");
                leaving = true;
                leaveDeadline = Now + SyncClientTimings.LeaveTimeout;
                resumeToken = null;
                resumeChannel = null;
            }
            else if (transportStarted)
            {
                StopTransport();
            }

            joined = false;
            memberOnServer = false;
            status = SyncConnectionStatus.Disconnected;
        }

        ClearChannelView();
        Publish();
    }

    public void Pump()
    {
        if (disposed)
            return;

        while (!disposed && transport.TryDequeue(out var transportEvent))
            Handle(transportEvent);

        if (disposed)
            return;

        var now = Now;
        if (leaving && leaveDeadline is { } deadline && now >= deadline)
        {
            log.Info(nameof(Pump), "server did not close after leave, stopping transport");
            CompleteLeave();
        }

        if (joinRetryAt is { } retryAt && now >= retryAt)
        {
            joinRetryAt = null;
            if (transportConnected && !joined && options is not null && !leaving)
                SendJoin();
        }

        SendLocationIfDue();
        Publish();
    }

    public void UpdateLocation(LocationSnapshot? snapshot)
    {
        if (disposed)
            return;

        location = snapshot;
        if (snapshot is null)
        {
            if (dialogue is not null)
                ExitDialogue();
            return;
        }

        SendLocationIfDue();
        Publish();
    }

    public void EnterDialogue(DialogueInfo info)
    {
        if (disposed)
            return;

        EndHold();
        dialogue = info;
        nextLineIndex = 0;
        occurrences.Reset();
        currentLine = null;
        releasedPosition = null;
        freeSkipShown = false;
        ownGroup = null;
        SendIfJoined(new DialogueEnterMessage(info.NpcKey, info.EventKey, info.Language));
        log.Debug(nameof(EnterDialogue), $"enter npcKey={info.NpcKey} eventKey={info.EventKey} language={info.Language}");
        Publish();
    }

    public int ShowLine(LineInput line)
    {
        if (disposed)
            return -1;

        if (dialogue is not { } current)
        {
            log.Error(nameof(ShowLine), $"{line.Kind} shown outside a dialogue, ignored");
            return -1;
        }

        EndHold();

        if (line.Kind == LineKind.Skip && SkipMode == CutsceneSkipMode.Free)
        {
            freeSkipShown = true;
            Publish();
            return -1;
        }

        freeSkipShown = false;
        var index = nextLineIndex++;
        var (textHash, lineKey) = Identify(line, current.Character);
        currentLine = new LineMessage(index, line.Kind, textHash, lineKey);
        releasedPosition = null;
        ownGroup = null;
        // Temporary M4 diagnostic (stuck barrier): remove with the fix.
        log.Info(nameof(ShowLine), $"line {index} {line.Kind} key={lineKey ?? "-"} joined={joined}");
        SendIfJoined(currentLine);
        Publish();
        return index;
    }

    public AdvanceDecision RequestAdvance()
    {
        if (disposed || !joined || freeSkipShown || currentLine is null)
            return AdvanceDecision.Proceed;

        if (holding)
            return AdvanceDecision.Hold;

        var position = new LinePosition(currentLine.LineIndex, currentLine.Kind);
        // The server ignores a second ready for a released line; holding again would never end.
        if (position == releasedPosition)
        {
            log.Info(nameof(RequestAdvance), $"line {position.LineIndex} {position.Kind} already released, advance passes");
            return AdvanceDecision.Proceed;
        }

        heldPosition = position;
        holding = true;
        holdResyncs = 0;
        // Temporary M4 diagnostic (stuck barrier): remove with the fix.
        log.Info(nameof(RequestAdvance), $"hold, ready sent for line {currentLine.LineIndex} {currentLine.Kind}");
        transport.Send(new ReadyMessage(currentLine.LineIndex, currentLine.Kind));
        Publish();
        return AdvanceDecision.Hold;
    }

    public void CancelHold()
    {
        if (disposed)
            return;

        EndHold();
        freeSkipShown = false;
        Publish();
    }

    public bool ContinueWithoutWaiting()
    {
        if (disposed || !holding || heldPosition is not { } held || !joined)
        {
            log.Info(nameof(ContinueWithoutWaiting), "no held line, nothing to continue");
            return false;
        }

        transport.Send(new ContinueWithoutWaitingMessage(held.LineIndex, held.Kind));
        return true;
    }

    public void ExitDialogue()
    {
        if (disposed)
            return;

        EndHold();
        freeSkipShown = false;
        if (dialogue is null)
            return;

        dialogue = null;
        currentLine = null;
        releasedPosition = null;
        ownGroup = null;
        SendIfJoined(new DialogueExitMessage());
        Publish();
    }

    public void Dispose()
    {
        if (disposed)
            return;

        FailOpen();
        disposed = true;
        transport.Dispose();
    }

    private void Handle(TransportEvent transportEvent)
    {
        switch (transportEvent)
        {
            case TransportConnected connected:
                OnTransportConnected(connected);
                break;
            case TransportDisconnected disconnected:
                OnTransportDisconnected(disconnected);
                break;
            case TransportMessage { Message: var message }:
                OnMessage(message);
                break;
        }
    }

    private void OnTransportConnected(TransportConnected connected)
    {
        transportConnected = true;
        log.Info(nameof(OnTransportConnected), $"connected, server {connected.ServerVersion}");
        if (options is null || leaving)
            return;

        status = SyncConnectionStatus.Joining;
        SendJoin();
    }

    private void OnTransportDisconnected(TransportDisconnected disconnected)
    {
        transportConnected = false;
        joined = false;
        memberOnServer = false;
        joinRetryAt = null;
        ownGroup = null;
        FailOpen();
        log.Info(nameof(OnTransportDisconnected), $"disconnected reason={disconnected.Reason} reconnect={disconnected.WillReconnect}");

        if (leaving)
        {
            CompleteLeave();
            return;
        }

        if (options is null)
            return;

        if (disconnected.WillReconnect)
        {
            status = SyncConnectionStatus.WaitingToReconnect;
            lastError = new SyncError(null, disconnected.Reason, $"Connection lost ({disconnected.Reason}).");
            return;
        }

        transportStarted = false;
        if (disconnected.Reason == DisconnectReason.Requested)
        {
            status = SyncConnectionStatus.Disconnected;
            return;
        }

        status = SyncConnectionStatus.Failed;
        lastError = new SyncError(null, disconnected.Reason, $"Connection closed ({disconnected.Reason}).");
    }

    private void OnMessage(ProtocolMessage message)
    {
        switch (message)
        {
            case JoinedMessage m:
                OnJoined(m);
                break;
            case MembersMessage m:
                members = m.Members;
                break;
            case GroupStateMessage m:
                OnGroupState(m);
                break;
            case ReleaseMessage m:
                OnRelease(m);
                break;
            case ErrorMessage m:
                OnError(m);
                break;
        }
    }

    private void OnJoined(JoinedMessage m)
    {
        joined = true;
        memberOnServer = true;
        joinRetryAt = null;
        status = SyncConnectionStatus.Joined;
        lastError = null;
        channel = m.Channel;
        memberId = m.MemberId;
        settings = m.Settings;
        resumeToken = m.ResumeToken;
        resumeChannel = m.Channel;
        log.Info(nameof(OnJoined), $"joined channel={m.Channel} resumed={m.Resumed} cutsceneSkip={m.Settings.CutsceneSkip}");
        SendStateSync();
    }

    private void OnGroupState(GroupStateMessage m)
    {
        // Temporary M4 diagnostic (stuck barrier): remove with the fix.
        log.Info(nameof(OnGroupState), $"group line {m.LineIndex} {m.Kind} ready {m.Members.Count(member => member.Ready)}/{m.Members.Count} own line {currentLine?.LineIndex.ToString() ?? "-"}");
        if (currentLine is null || currentLine.LineIndex != m.LineIndex || currentLine.Kind != m.Kind)
            return;

        var holdUntil = m.HoldUntil is { } ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : (DateTimeOffset?)null;
        ownGroup = new GroupSummary(
            m.Members.Count(member => member.Ready), m.Members.Count, holdUntil, m.Members, m.NearbyCount, m.Others ?? []);
    }

    private void OnRelease(ReleaseMessage m)
    {
        // Temporary M4 diagnostic (stuck barrier): remove with the fix.
        log.Info(nameof(OnRelease), $"release line {m.LineIndex} {m.Kind} holding={holding} held={heldPosition?.LineIndex.ToString() ?? "-"}");
        if (!holding || heldPosition != new LinePosition(m.LineIndex, m.Kind))
            return;

        var released = heldPosition;
        EndHold();
        releasedPosition = released;
        ownGroup = null;
        Publish();
        AdvanceReleased?.Invoke(released);
    }

    private void OnError(ErrorMessage m)
    {
        log.Error(nameof(OnError), $"server error {m.Code}: {m.Message}");
        switch (m.Code)
        {
            case ErrorCode.AuthFailed or ErrorCode.InvalidChannel:
                Disconnect();
                status = SyncConnectionStatus.Failed;
                lastError = new SyncError(m.Code, null, m.Message);
                break;
            case ErrorCode.RateLimited:
                lastError = new SyncError(m.Code, null, m.Message);
                joinRetryAt = Now + SyncClientTimings.RateLimitRetry;
                break;
            case ErrorCode.NotReady or ErrorCode.NotJoined:
                OnHoldRejected();
                break;
            default:
                lastError = new SyncError(m.Code, null, m.Message);
                break;
        }
    }

    private void OnHoldRejected()
    {
        if (!holding || heldPosition is not { } held)
            return;

        if (holdResyncs > 0)
        {
            log.Info(nameof(OnHoldRejected), "hold rejected again after a re-sync, continuing without the group");
            FailOpen();
            return;
        }

        holdResyncs++;
        SendStateSync();
        transport.Send(new ReadyMessage(held.LineIndex, held.Kind));
    }

    private void SendStateSync()
    {
        if (location is { } snapshot)
            SendLocation(snapshot);

        if (dialogue is { } current)
        {
            transport.Send(new DialogueEnterMessage(current.NpcKey, current.EventKey, current.Language));
            if (currentLine is not null)
                transport.Send(currentLine);
        }
        else
        {
            transport.Send(new DialogueExitMessage());
        }
    }

    private void SendJoin()
    {
        if (options is not { } o)
            return;

        var token = string.Equals(resumeChannel, o.Channel, StringComparison.Ordinal) ? resumeToken : null;
        transport.Send(new JoinMessage(o.Channel, o.Password, o.DisplayName, new ChannelSettings(o.CutsceneSkip), token));
        log.Info(nameof(SendJoin), $"join channel={o.Channel} cutsceneSkip={o.CutsceneSkip} resume={token is not null}");
    }

    private void SwitchChannel()
    {
        FailOpen();
        joined = false;
        ownGroup = null;
        status = SyncConnectionStatus.Joining;
        SendJoin();
    }

    private void SendLocationIfDue()
    {
        if (!joined || location is not { } snapshot)
            return;

        var elapsed = lastLocationSentAt is { } sentAt ? Now - sentAt : TimeSpan.MaxValue;
        var changed = snapshot != lastSentLocation;
        if ((changed && elapsed >= SyncClientTimings.LocationMinInterval) || elapsed >= SyncClientTimings.LocationMaxInterval)
            SendLocation(snapshot);
    }

    private void SendLocation(LocationSnapshot snapshot)
    {
        transport.Send(new LocationMessage(snapshot.WorldId, snapshot.TerritoryId, snapshot.InstanceId, snapshot.X, snapshot.Y, snapshot.Z));
        lastSentLocation = snapshot;
        lastLocationSentAt = Now;
    }

    private void SendIfJoined(ProtocolMessage message)
    {
        if (joined)
            transport.Send(message);
    }

    private (string TextHash, string? LineKey) Identify(LineInput line, LocalCharacterName character)
    {
        if (line.Kind == LineKind.Skip)
            return (string.Empty, null);

        var normalized = line.Texts.Select(text => identity.Normalize(text, character)).ToList();
        var textHash = identity.TextHash(line.Kind, normalized);
        var rowKey = identity.ResolveRowKey(line.Texts, line.Candidates, character);
        var lineKey = rowKey is null ? null : identity.LineKey(rowKey, occurrences.Next(rowKey));
        return (textHash, lineKey);
    }

    private void StartConnection(ChannelOptions channelOptions)
    {
        options = channelOptions;
        transportStarted = true;
        transportConnected = false;
        status = SyncConnectionStatus.Connecting;
        lastError = null;
        transport.Start(channelOptions.ServerUrl);
    }

    private void StopTransport()
    {
        transport.Stop();
        transportStarted = false;
        transportConnected = false;
    }

    private void CompleteLeave()
    {
        leaving = false;
        leaveDeadline = null;
        StopTransport();
        if (pendingConnect is { } next)
        {
            pendingConnect = null;
            StartConnection(next);
        }
    }

    private void RejectOptions(ErrorCode code, string message)
    {
        log.Error(nameof(Connect), message);
        lastError = new SyncError(code, null, message);
        if (!transportStarted)
            status = SyncConnectionStatus.Failed;
        Publish();
    }

    private void ClearChannelView()
    {
        channel = null;
        memberId = null;
        settings = null;
        members = [];
        ownGroup = null;
    }

    private void FailOpen()
    {
        if (!holding || heldPosition is not { } released)
            return;

        EndHold();
        ownGroup = null;
        Publish();
        AdvanceReleased?.Invoke(released);
    }

    private void EndHold()
    {
        holding = false;
        heldPosition = null;
        holdResyncs = 0;
    }

    private void Publish()
    {
        if (disposed)
            return;

        var position = currentLine is null ? null : new LinePosition(currentLine.LineIndex, currentLine.Kind);
        var next = new SyncClientState(status, lastError, channel, memberId, settings, members, ownGroup, holding, position);
        if (next == State)
            return;

        State = next;
        StateChanged?.Invoke();
    }
}

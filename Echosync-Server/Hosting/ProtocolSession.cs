using System.Net;
using Echosync.Data.Protocol;
using Echosync.Server.Sync;
using Microsoft.Extensions.Logging;

namespace Echosync.Server.Hosting;

internal sealed class ProtocolSession(
    WebSocketConnection connection,
    IPAddress clientAddress,
    ISyncEngine engine,
    IProtocolCodec codec,
    IJoinThrottle throttle,
    IMemberActivityFeed feed,
    ILogger logger) : IConnectionListener
{
    private readonly Lock gate = new();
    private bool helloReceived;
    private bool closed;
    private Membership? membership;

    public void OnMessage(ReadOnlySpan<byte> utf8Json)
    {
        lock (gate)
        {
            if (closed || connection.IsClosing)
                return;
            if (codec.TryDecode(utf8Json, out var message, out _))
                Dispatch(message);
            else
                RejectUndecodable();
        }
    }

    public void OnInvalidMessage()
    {
        lock (gate)
        {
            if (!closed && !connection.IsClosing)
                RejectUndecodable();
        }
    }

    public void OnClosed()
    {
        lock (gate)
        {
            if (closed)
                return;
            closed = true;
            engine.Disconnect(connection);
            var close = connection.CloseRequest;
            if (membership is { } current && close?.Code != ProtocolCloseCodes.Replaced)
                feed.PublishGone(current.Channel, current.MemberId);
            logger.LogInformation("Connection from {Address} closed with {Code} (member {MemberId})",
                clientAddress, close?.Code, membership?.MemberId ?? "-");
        }
    }

    private void Dispatch(ProtocolMessage message)
    {
        if (!helloReceived && message is not HelloMessage)
        {
            ClosePolicy(ErrorCode.BadMessage, "The first message must be hello.");
            return;
        }

        switch (message)
        {
            case HelloMessage hello:
                HandleHello(hello);
                break;
            case PingMessage:
                connection.Enqueue(new PongMessage());
                break;
            case JoinMessage join:
                HandleJoin(join);
                break;
            case LeaveMessage leave when membership is { } current:
                engine.Handle(connection, leave);
                membership = null;
                feed.PublishGone(current.Channel, current.MemberId);
                logger.LogInformation("Member {MemberId} left channel {Channel}", current.MemberId, current.Channel);
                connection.Close(ProtocolCloseCodes.Normal, "Left", flushPending: true);
                break;
            case LocationMessage or DialogueEnterMessage or LineMessage or ReadyMessage
                or ContinueWithoutWaitingMessage or DialogueExitMessage or SkipPromptMessage or CutsceneMessage
                when membership is { } current:
                engine.Handle(connection, message);
                feed.PublishMessage(current.Channel, current.MemberId, message);
                break;
            case not null when membership is null:
                connection.Enqueue(new ErrorMessage(ErrorCode.NotJoined, "Join a channel first."));
                break;
            default:
                connection.Enqueue(new ErrorMessage(ErrorCode.BadMessage, "This message type is not accepted from a client."));
                break;
        }
    }

    private void HandleHello(HelloMessage hello)
    {
        if (hello.Protocol != ProtocolConstants.ProtocolVersion)
        {
            logger.LogInformation("Connection from {Address} rejected: client protocol {Protocol}", clientAddress, hello.Protocol);
            ClosePolicy(ErrorCode.ProtocolMismatch,
                $"This server speaks Echosync protocol {ProtocolConstants.ProtocolVersion}, update the plugin.");
            return;
        }

        helloReceived = true;
        connection.Enqueue(new WelcomeMessage(ProtocolConstants.ProtocolVersion, ServerVersion.Current));
    }

    private void HandleJoin(JoinMessage join)
    {
        if (throttle.IsLimited(clientAddress))
        {
            logger.LogWarning("Join from {Address} rate limited", clientAddress);
            connection.Enqueue(new ErrorMessage(ErrorCode.RateLimited, "Too many failed joins, try again in a minute."));
            return;
        }

        var result = engine.Join(connection, join);
        if (result.Failure is { } failure)
        {
            throttle.RecordFailure(clientAddress);
            logger.LogWarning("Join from {Address} failed: {Code}", clientAddress, failure.Code);
            connection.Enqueue(failure);
            return;
        }

        if (membership is { } previous && previous.Channel != join.Channel)
            feed.PublishGone(previous.Channel, previous.MemberId);
        membership = new Membership(join.Channel, result.MemberId!);
        if (result.ReplacedClient is ISyncConnection replaced)
            replaced.Close(ProtocolCloseCodes.Replaced, "Replaced by a new connection", flushPending: false);
        logger.LogInformation("Member {MemberId} joined channel {Channel} from {Address} (resumed: {Resumed})",
            result.MemberId, join.Channel, clientAddress, result.Resumed);
    }

    private void RejectUndecodable()
    {
        if (helloReceived)
            connection.Enqueue(new ErrorMessage(ErrorCode.BadMessage, "The message could not be decoded."));
        else
            ClosePolicy(ErrorCode.BadMessage, "The first message must be hello.");
    }

    private void ClosePolicy(ErrorCode code, string message)
    {
        connection.Enqueue(new ErrorMessage(code, message));
        connection.Close(ProtocolCloseCodes.PolicyViolation, message, flushPending: true);
    }

    private sealed record Membership(string Channel, string MemberId);
}

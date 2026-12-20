using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Echosync.Data.Protocol;

namespace Echosync.Core.Transport;

public sealed class WebSocketSyncTransport : ISyncTransport
{
    internal static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(10);
    internal static readonly TimeSpan LivenessTimeout = TimeSpan.FromSeconds(15);
    internal static readonly TimeSpan GracefulCloseTimeout = TimeSpan.FromSeconds(2);

    private readonly IProtocolCodec codec;
    private readonly TimeProvider time;
    private readonly IJitterSource jitter;
    private readonly IWebSocketConnector connector;
    private readonly ICoreLog log;
    private readonly string clientVersion;

    private readonly object gate = new();
    private readonly ConcurrentQueue<TransportEvent> inbox = new();
    private int generation;
    private TransportStatus status = TransportStatus.Stopped;
    private bool disposed;
    private CancellationTokenSource? runCancellation;
    private Connection? current;

    public WebSocketSyncTransport(
        IProtocolCodec codec,
        TimeProvider time,
        IJitterSource jitter,
        IWebSocketConnector connector,
        ICoreLog log,
        string clientVersion)
    {
        this.codec = codec;
        this.time = time;
        this.jitter = jitter;
        this.connector = connector;
        this.log = log;
        this.clientVersion = clientVersion;
    }

    public TransportStatus Status
    {
        get
        {
            lock (gate)
                return status;
        }
    }

    public void Start(string serverUrl)
    {
        Retired retired;
        CancellationTokenSource? run = null;
        Uri? uri;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            retired = RetireLocked(emitRequested: true);
            if (ServerUrl.TryNormalize(serverUrl, out uri))
            {
                run = new CancellationTokenSource();
                runCancellation = run;
                status = TransportStatus.Connecting;
            }
            else
            {
                status = TransportStatus.Failed;
                inbox.Enqueue(new TransportDisconnected(DisconnectReason.InvalidUrl, false, null));
            }
        }

        Release(retired);
        if (uri is null || run is null)
        {
            log.Error(nameof(Start), "Invalid server URL; expected ws://, wss://, http:// or https://");
            return;
        }

        log.Info(nameof(Start), $"Connecting to {uri.Authority}{uri.AbsolutePath}");
        var token = run.Token;
        _ = Task.Run(() => RunAsync(uri, token));
    }

    public void Stop()
    {
        Retired retired;
        lock (gate)
        {
            if (disposed)
                return;
            retired = RetireLocked(emitRequested: true);
        }
        Release(retired);
    }

    public bool Send(ProtocolMessage message)
    {
        lock (gate)
        {
            if (disposed || status != TransportStatus.Connected || current is null)
                return false;
            return current.Outbox.Writer.TryWrite(message);
        }
    }

    public bool TryDequeue(out TransportEvent transportEvent) => inbox.TryDequeue(out transportEvent!);

    public void Dispose()
    {
        Retired retired;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            retired = RetireLocked(emitRequested: false);
            inbox.Clear();
        }
        Release(retired);
    }

    private Retired RetireLocked(bool emitRequested)
    {
        var wasActive = status is TransportStatus.Connecting or TransportStatus.Connected or TransportStatus.WaitingToReconnect;
        if (emitRequested && wasActive)
            inbox.Enqueue(new TransportDisconnected(DisconnectReason.Requested, false, null));

        generation++;
        status = TransportStatus.Stopped;
        var retired = new Retired(current, runCancellation);
        current = null;
        runCancellation = null;
        return retired;
    }

    // Runs outside the lock: cancellation and close start continuations that take the lock themselves.
    private void Release(Retired retired)
    {
        retired.Run?.Cancel();
        if (retired.Connection is { } connection)
            BeginGracefulClose(connection);
    }

    private async Task RunAsync(Uri uri, CancellationToken token)
    {
        try
        {
            var failedAttempts = 0;
            while (true)
            {
                Connection connection;
                lock (gate)
                {
                    if (token.IsCancellationRequested)
                        return;
                    connection = new Connection(++generation);
                    current = connection;
                    status = TransportStatus.Connecting;
                }

                var outcome = await RunAttemptAsync(connection, uri, token).ConfigureAwait(false);

                var delay = Task.CompletedTask;
                TimeSpan? retryIn = null;
                lock (gate)
                {
                    if (connection.Generation != generation)
                        return;
                    generation++;
                    current = null;
                    if (outcome.Reconnect)
                    {
                        if (connection.Welcomed)
                            failedAttempts = 0;
                        retryIn = ReconnectBackoff.Delay(failedAttempts++, jitter.NextUnit());
                        status = TransportStatus.WaitingToReconnect;
                        // The timer exists before the event is visible, so a consumer can drive the clock from it.
                        delay = Task.Delay(retryIn.Value, time, token);
                    }
                    else
                    {
                        status = outcome.Reason == DisconnectReason.Left ? TransportStatus.Stopped : TransportStatus.Failed;
                    }
                    inbox.Enqueue(new TransportDisconnected(outcome.Reason, outcome.Reconnect, retryIn));
                }

                connection.Abort();
                log.Info(nameof(RunAsync), retryIn is { } wait
                    ? $"Disconnected ({outcome.Reason}), reconnecting in {wait.TotalSeconds:0.###} s"
                    : $"Disconnected ({outcome.Reason}), not reconnecting");
                if (!outcome.Reconnect)
                    return;

                try
                {
                    await delay.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
        catch (Exception exception)
        {
            log.Error(nameof(RunAsync), $"Transport loop failed: {exception.Message}");
        }
    }

    private async Task<AttemptOutcome> RunAttemptAsync(Connection connection, Uri uri, CancellationToken runToken)
    {
        connection.StartHandshakeTimer(time, () => Fail(connection, DisconnectReason.HandshakeTimeout, reconnect: true));

        WebSocket socket;
        try
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(runToken, connection.AbortToken);
            socket = await connector.ConnectAsync(uri, linked.Token).ConfigureAwait(false);
        }
        catch (WebSocketUpgradeRejectedException exception)
        {
            log.Error(nameof(RunAttemptAsync), $"Upgrade rejected with HTTP {exception.StatusCode}");
            connection.TrySetOutcome(new AttemptOutcome(DisconnectReason.UpgradeRejected, true));
            return await connection.Outcome.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            connection.TrySetOutcome(new AttemptOutcome(DisconnectReason.Requested, false));
            return await connection.Outcome.ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            log.Warning(nameof(RunAttemptAsync), $"Connect failed: {exception.Message}");
            connection.TrySetOutcome(new AttemptOutcome(DisconnectReason.Network, true));
            return await connection.Outcome.ConfigureAwait(false);
        }

        if (!connection.Attach(socket))
        {
            socket.Abort();
            socket.Dispose();
            return await connection.Outcome.ConfigureAwait(false);
        }

        connection.Outbox.Writer.TryWrite(new HelloMessage(ProtocolConstants.ProtocolVersion, clientVersion));
        connection.SendLoop = SendLoopAsync(connection, socket);
        connection.ReceiveLoop = ReceiveLoopAsync(connection, socket);
        return await connection.Outcome.ConfigureAwait(false);
    }

    private async Task SendLoopAsync(Connection connection, WebSocket socket)
    {
        try
        {
            await foreach (var message in connection.Outbox.Reader.ReadAllAsync(connection.AbortToken).ConfigureAwait(false))
            {
                if (message is LeaveMessage)
                    connection.LeaveSent = true;
                var bytes = Encoding.UTF8.GetBytes(codec.Encode(message));
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, connection.AbortToken).ConfigureAwait(false);
                log.Debug(nameof(SendLoopAsync), $"Sent {message.GetType().Name}");
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            log.Debug(nameof(SendLoopAsync), $"Send failed: {exception.Message}");
            Fail(connection, DisconnectReason.Network, reconnect: true);
        }
    }

    private async Task ReceiveLoopAsync(Connection connection, WebSocket socket)
    {
        var buffer = new byte[ProtocolLimits.MaxServerMessageBytes];
        var count = 0;
        var oversized = false;
        try
        {
            while (true)
            {
                var target = oversized ? buffer.AsMemory() : buffer.AsMemory(count);
                var result = await socket.ReceiveAsync(target, connection.AbortToken).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    var closeStatus = (int?)socket.CloseStatus;
                    await AnswerCloseAsync(socket).ConfigureAwait(false);
                    if (!connection.TrySetOutcome(ClassifyClose(closeStatus, connection.LeaveSent)))
                        log.Debug(nameof(ReceiveLoopAsync), $"Ignored close {closeStatus} of retired connection {connection.Generation}");
                    return;
                }

                if (!oversized)
                    count += result.Count;
                if (!result.EndOfMessage)
                {
                    if (!oversized && count == buffer.Length)
                        oversized = true;
                    continue;
                }

                if (oversized)
                    log.Error(nameof(ReceiveLoopAsync), $"Dropped a server message over {ProtocolLimits.MaxServerMessageBytes} bytes");
                else if (result.MessageType != WebSocketMessageType.Text)
                    log.Error(nameof(ReceiveLoopAsync), "Dropped a binary server message");
                else
                    HandleFrame(connection, buffer.AsSpan(0, count));

                count = 0;
                oversized = false;
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            log.Debug(nameof(ReceiveLoopAsync), $"Receive failed: {exception.Message}");
            Fail(connection, DisconnectReason.Network, reconnect: true);
        }
    }

    private async Task AnswerCloseAsync(WebSocket socket)
    {
        if (socket.State != WebSocketState.CloseReceived)
            return;
        try
        {
            using var timeout = new CancellationTokenSource(GracefulCloseTimeout, time);
            await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            log.Debug(nameof(AnswerCloseAsync), $"Close answer failed: {exception.Message}");
        }
    }

    private void HandleFrame(Connection connection, ReadOnlySpan<byte> frame)
    {
        if (!codec.TryDecode(frame, ProtocolLimits.MaxServerMessageBytes, out var message, out var errorCode))
        {
            log.Error(nameof(HandleFrame), $"Dropped an undecodable server message ({errorCode})");
            return;
        }

        connection.OnServerMessage(LivenessTimeout);

        if (!connection.Welcomed)
        {
            switch (message)
            {
                case WelcomeMessage { Protocol: ProtocolConstants.ProtocolVersion } welcome:
                    CompleteHandshake(connection, welcome);
                    break;
                case ErrorMessage { Code: ErrorCode.ProtocolMismatch }:
                    log.Error(nameof(HandleFrame), "Server rejected protocol version");
                    Fail(connection, DisconnectReason.ProtocolMismatch, reconnect: false);
                    break;
                default:
                    log.Error(nameof(HandleFrame), $"Ignored {message.GetType().Name} before a valid welcome");
                    break;
            }
            return;
        }

        switch (message)
        {
            case PongMessage:
                return;
            case ErrorMessage { Code: ErrorCode.ProtocolMismatch }:
                EnqueueMessage(connection, message);
                Fail(connection, DisconnectReason.ProtocolMismatch, reconnect: false);
                return;
            default:
                EnqueueMessage(connection, message);
                return;
        }
    }

    private void CompleteHandshake(Connection connection, WelcomeMessage welcome)
    {
        connection.MarkWelcomed(time, LivenessTimeout, () => OnLivenessTimer(connection));
        lock (gate)
        {
            if (disposed || connection.Generation != generation || connection.Outcome.IsCompleted)
                return;
            status = TransportStatus.Connected;
            inbox.Enqueue(new TransportConnected(welcome.ServerVersion));
        }
        log.Info(nameof(CompleteHandshake), $"Connected, server version {welcome.ServerVersion}");
    }

    private void EnqueueMessage(Connection connection, ProtocolMessage message)
    {
        lock (gate)
        {
            if (!disposed && connection.Generation == generation && !connection.Outcome.IsCompleted)
            {
                inbox.Enqueue(new TransportMessage(message));
                return;
            }
        }
        log.Debug(nameof(EnqueueMessage), $"Dropped {message.GetType().Name} of retired connection {connection.Generation}");
    }

    private void OnLivenessTimer(Connection connection)
    {
        if (connection.OnLivenessExpired(LivenessTimeout))
        {
            log.Info(nameof(OnLivenessTimer), "No server message after ping, connection is dead");
            Fail(connection, DisconnectReason.DeadConnection, reconnect: true);
            return;
        }
        connection.Outbox.Writer.TryWrite(new PingMessage());
    }

    private static void Fail(Connection connection, DisconnectReason reason, bool reconnect)
    {
        if (connection.TrySetOutcome(new AttemptOutcome(reason, reconnect)))
            connection.CancelLoops();
    }

    private void BeginGracefulClose(Connection connection)
    {
        connection.TrySetOutcome(new AttemptOutcome(DisconnectReason.Requested, false));
        var socket = connection.Retire();
        if (socket is null || socket.State != WebSocketState.Open)
        {
            connection.Abort();
            return;
        }
        _ = GracefulCloseAsync(connection, socket);
    }

    private async Task GracefulCloseAsync(Connection connection, WebSocket socket)
    {
        using var deadlineCancellation = new CancellationTokenSource();
        var deadline = Task.Delay(GracefulCloseTimeout, time, deadlineCancellation.Token);
        try
        {
            connection.Outbox.Writer.TryComplete();
            if (connection.SendLoop is { } sendLoop)
                await Task.WhenAny(sendLoop, deadline).ConfigureAwait(false);
            if (!deadline.IsCompleted && socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                var close = socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, connection.AbortToken);
                await Task.WhenAny(close, deadline).ConfigureAwait(false);
                if (connection.ReceiveLoop is { } receiveLoop)
                    await Task.WhenAny(receiveLoop, deadline).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            log.Debug(nameof(GracefulCloseAsync), $"Graceful close failed: {exception.Message}");
        }
        finally
        {
            deadlineCancellation.Cancel();
            connection.Abort();
        }
    }

    private static AttemptOutcome ClassifyClose(int? closeStatus, bool leaveSent) => closeStatus switch
    {
        ProtocolCloseCodes.Normal when leaveSent => new AttemptOutcome(DisconnectReason.Left, false),
        ProtocolCloseCodes.ServerShutdown => new AttemptOutcome(DisconnectReason.ServerShutdown, true),
        ProtocolCloseCodes.PolicyViolation => new AttemptOutcome(DisconnectReason.PolicyViolation, false),
        ProtocolCloseCodes.Idle => new AttemptOutcome(DisconnectReason.Idle, true),
        ProtocolCloseCodes.Replaced => new AttemptOutcome(DisconnectReason.Replaced, false),
        ProtocolCloseCodes.SendQueueOverflow => new AttemptOutcome(DisconnectReason.SendQueueOverflow, true),
        _ => new AttemptOutcome(DisconnectReason.Network, true),
    };

    private readonly record struct AttemptOutcome(DisconnectReason Reason, bool Reconnect);

    private readonly record struct Retired(Connection? Connection, CancellationTokenSource? Run);

    private sealed class Connection(int generation)
    {
        private readonly object sync = new();
        private readonly TaskCompletionSource<AttemptOutcome> outcome = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource abort = new();
        private WebSocket? socket;
        private ITimer? handshakeTimer;
        private ITimer? livenessTimer;
        private bool pingPending;
        private bool retired;
        private volatile bool welcomed;
        private volatile bool leaveSent;

        public int Generation { get; } = generation;

        public Channel<ProtocolMessage> Outbox { get; } =
            Channel.CreateUnbounded<ProtocolMessage>(new UnboundedChannelOptions { SingleReader = true });

        public Task<AttemptOutcome> Outcome => outcome.Task;

        public CancellationToken AbortToken => abort.Token;

        public bool Welcomed => welcomed;

        public bool LeaveSent
        {
            get => leaveSent;
            set => leaveSent = value;
        }

        public Task? SendLoop { get; set; }

        public Task? ReceiveLoop { get; set; }

        public bool TrySetOutcome(AttemptOutcome result) => outcome.TrySetResult(result);

        public void StartHandshakeTimer(TimeProvider time, Action onTimeout)
        {
            lock (sync)
            {
                if (!retired)
                    handshakeTimer = time.CreateTimer(_ => onTimeout(), null, HandshakeTimeout, Timeout.InfiniteTimeSpan);
            }
        }

        public bool Attach(WebSocket connected)
        {
            lock (sync)
            {
                if (retired || outcome.Task.IsCompleted)
                    return false;
                socket = connected;
                return true;
            }
        }

        public void MarkWelcomed(TimeProvider time, TimeSpan liveness, Action onExpired)
        {
            lock (sync)
            {
                if (retired)
                    return;
                handshakeTimer?.Dispose();
                handshakeTimer = null;
                livenessTimer = time.CreateTimer(_ => onExpired(), null, liveness, Timeout.InfiniteTimeSpan);
                welcomed = true;
            }
        }

        public void OnServerMessage(TimeSpan liveness)
        {
            lock (sync)
            {
                pingPending = false;
                livenessTimer?.Change(liveness, Timeout.InfiniteTimeSpan);
            }
        }

        // True when a ping was already pending (dead); otherwise marks the ping as pending and re-arms.
        public bool OnLivenessExpired(TimeSpan liveness)
        {
            lock (sync)
            {
                if (pingPending)
                    return true;
                pingPending = true;
                livenessTimer?.Change(liveness, Timeout.InfiniteTimeSpan);
                return false;
            }
        }

        public WebSocket? Retire()
        {
            lock (sync)
            {
                retired = true;
                DisposeTimersLocked();
                return socket;
            }
        }

        public void CancelLoops()
        {
            try
            {
                abort.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        public void Abort()
        {
            WebSocket? toAbort;
            lock (sync)
            {
                retired = true;
                DisposeTimersLocked();
                toAbort = socket;
            }
            Outbox.Writer.TryComplete();
            CancelLoops();
            if (toAbort is not null)
            {
                toAbort.Abort();
                toAbort.Dispose();
            }
        }

        private void DisposeTimersLocked()
        {
            handshakeTimer?.Dispose();
            livenessTimer?.Dispose();
            handshakeTimer = null;
            livenessTimer = null;
        }
    }
}

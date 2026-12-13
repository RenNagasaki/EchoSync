using System.Net;
using System.Net.WebSockets;
using Echosync.Data.Protocol;
using Echosync.Server.Sync;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Echosync.Server.Hosting;

public interface ISyncConnectionHandler
{
    Task HandleAsync(HttpContext context);

    Task HandleLegacyAsync(HttpContext context);
}

public sealed class SyncConnectionHandler(
    ISyncEngine engine,
    IProtocolCodec codec,
    IJoinThrottle throttle,
    IMemberActivityFeed feed,
    TimeProvider timeProvider,
    IHostApplicationLifetime lifetime,
    IOptions<EchosyncServerOptions> options,
    ILogger<SyncConnectionHandler> logger) : ISyncConnectionHandler
{
    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        var address = ClientAddress(context);
        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        logger.LogInformation("Connection opened from {Address}", address);
        var connection = new WebSocketConnection(socket, codec, timeProvider, options.Value);
        var session = new ProtocolSession(connection, address, engine, codec, throttle, feed, logger);
        await connection.RunAsync(session, lifetime.ApplicationStopping);
    }

    public async Task HandleLegacyAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        logger.LogInformation("Legacy client from {Address} told to update", ClientAddress(context));
        using var timeout = new CancellationTokenSource(options.Value.CloseTimeout, timeProvider);
        try
        {
            await socket.CloseAsync(
                (WebSocketCloseStatus)ProtocolCloseCodes.PolicyViolation,
                ProtocolConstants.LegacyClientCloseReason,
                timeout.Token);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException)
        {
        }
    }

    private static IPAddress ClientAddress(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } address
            ? address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address
            : IPAddress.None;
}

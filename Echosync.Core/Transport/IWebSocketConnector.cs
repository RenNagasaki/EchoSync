using System.Net;
using System.Net.WebSockets;

namespace Echosync.Core.Transport;

public interface IWebSocketConnector
{
    // Returns an open socket; throws WebSocketUpgradeRejectedException when the server answers without 101.
    Task<WebSocket> ConnectAsync(Uri uri, CancellationToken cancellationToken);
}

public sealed class WebSocketUpgradeRejectedException(int statusCode, Exception? innerException)
    : Exception($"The server answered the WebSocket upgrade with HTTP {statusCode}.", innerException)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class ClientWebSocketConnector : IWebSocketConnector
{
    public async Task<WebSocket> ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        try
        {
            await socket.ConnectAsync(uri, cancellationToken).ConfigureAwait(false);
            return socket;
        }
        catch (WebSocketException exception) when (IsRejectedUpgrade(socket, exception))
        {
            var statusCode = (int)socket.HttpStatusCode;
            socket.Dispose();
            throw new WebSocketUpgradeRejectedException(statusCode, exception);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static bool IsRejectedUpgrade(ClientWebSocket socket, WebSocketException exception) =>
        (socket.HttpStatusCode != 0 && socket.HttpStatusCode != HttpStatusCode.SwitchingProtocols)
        || exception.WebSocketErrorCode == WebSocketError.NotAWebSocket;
}

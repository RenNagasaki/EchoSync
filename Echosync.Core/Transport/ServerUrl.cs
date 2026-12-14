using System.Diagnostics.CodeAnalysis;
using Echosync.Data.Protocol;

namespace Echosync.Core.Transport;

internal static class ServerUrl
{
    public static bool TryNormalize(string? configured, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(configured) || !Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var parsed))
            return false;

        var scheme = parsed.Scheme switch
        {
            "ws" or "http" => "ws",
            "wss" or "https" => "wss",
            _ => null,
        };
        if (scheme is null || string.IsNullOrEmpty(parsed.Host))
            return false;

        var path = parsed.AbsolutePath.TrimEnd('/');
        if (!path.EndsWith(ProtocolConstants.WebSocketPath, StringComparison.Ordinal))
            path += ProtocolConstants.WebSocketPath;

        var builder = new UriBuilder(parsed)
        {
            Scheme = scheme,
            Path = path,
            Fragment = string.Empty,
        };
        if (parsed.IsDefaultPort)
            builder.Port = -1;
        uri = builder.Uri;
        return true;
    }
}

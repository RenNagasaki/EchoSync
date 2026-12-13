using System.Reflection;

namespace Echosync.Server.Hosting;

public static class ServerVersion
{
    public static string Current { get; } = Read();

    private static string Read()
    {
        var informational = typeof(ServerVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(informational))
            return typeof(ServerVersion).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        var metadataStart = informational.IndexOf('+');
        return metadataStart < 0 ? informational : informational[..metadataStart];
    }
}

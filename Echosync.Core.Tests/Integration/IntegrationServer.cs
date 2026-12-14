using Echosync.Server.Hosting;
using Echosync.Server.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Echosync.Core.Tests.Integration;

internal sealed class IntegrationServer : IAsyncDisposable
{
    private readonly WebApplication app;
    private bool stopped;

    private IntegrationServer(WebApplication app, string url)
    {
        this.app = app;
        Url = url;
    }

    public string Url { get; }

    public static async Task<IntegrationServer> StartAsync()
    {
        var configuration = new Dictionary<string, string?>
        {
            ["Echosync:Port"] = "0",
            ["Echosync:ListenAddress"] = "127.0.0.1",
            ["Echosync:LogDirectory"] = "",
            ["Logging:LogLevel:Default"] = "Warning",
        };
        var app = EchosyncServerHost.Build([], builder =>
        {
            builder.Configuration.AddInMemoryCollection(configuration);
            builder.Services.AddSingleton<IPasswordHasher>(new Pbkdf2PasswordHasher(iterations: 1));
            builder.Services.AddSingleton<IConsoleInput>(new TextReaderConsoleInput(TextReader.Null));
        });
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new IntegrationServer(app, $"ws://127.0.0.1:{new Uri(address).Port}");
    }

    public async Task StopAsync()
    {
        if (stopped)
            return;
        stopped = true;
        await app.StopAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        await app.DisposeAsync();
    }
}

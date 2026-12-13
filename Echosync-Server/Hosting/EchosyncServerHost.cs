using System.Net;
using Echosync.Data.Protocol;
using Echosync.Server.Bot;
using Echosync.Server.Logging;
using Echosync.Server.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Echosync.Server.Hosting;

public static class EchosyncServerHost
{
    // configure runs after the defaults are registered, so it can add configuration or replace services.
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder(args);
        AddServices(builder);
        configure?.Invoke(builder);
        builder.WebHost.ConfigureKestrel(ConfigureKestrel);

        var app = builder.Build();
        app.UseForwardedHeaders();
        app.UseWebSockets();
        app.Map(ProtocolConstants.WebSocketPath, (RequestDelegate)(context =>
            context.RequestServices.GetRequiredService<ISyncConnectionHandler>().HandleAsync(context)));
        app.Map(ProtocolConstants.LegacyWebSocketPath, (RequestDelegate)(context =>
            context.RequestServices.GetRequiredService<ISyncConnectionHandler>().HandleLegacyAsync(context)));
        return app;
    }

    private static void AddServices(WebApplicationBuilder builder)
    {
        var services = builder.Services;
        services.AddOptions<EchosyncServerOptions>()
            .Bind(builder.Configuration.GetSection(EchosyncServerOptions.SectionName))
            .Validate(o => o.Port is >= 0 and <= 65535, "Echosync:Port must be 0-65535.")
            .Validate(o => o.ListenAddress.Length == 0 || IPAddress.TryParse(o.ListenAddress, out _), "Echosync:ListenAddress must be an IP address.")
            .Validate(o => TryParseProxies(o.TrustedProxies, out _, out _), "Echosync:TrustedProxies must list IP addresses or CIDR networks.")
            .Validate(o => o.ForwardLimit >= 1, "Echosync:ForwardLimit must be at least 1.")
            .Validate(o => o.SendQueueCapacity >= 1, "Echosync:SendQueueCapacity must be at least 1.")
            .Validate(o => o.IdleTimeout > TimeSpan.Zero && o.CloseTimeout > TimeSpan.Zero && o.TickInterval > TimeSpan.Zero
                           && o.FailedJoinWindow > TimeSpan.Zero && o.EmptyChannelRemovalDelay > TimeSpan.Zero,
                "Echosync timeouts and intervals must be positive.")
            .Validate(o => o.FailedJoinLimit >= 1, "Echosync:FailedJoinLimit must be at least 1.")
            .ValidateOnStart();

        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<EchosyncServerOptions>>(ConfigureForwardedHeaders);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher>(new Pbkdf2PasswordHasher());
        services.AddSingleton(provider => new SyncEngineOptions
        {
            EmptyChannelRemovalDelay = provider.GetRequiredService<IOptions<EchosyncServerOptions>>().Value.EmptyChannelRemovalDelay,
        });
        services.AddSingleton<ISyncEngine, SyncEngine>();
        services.AddSingleton<IProtocolCodec, ProtocolCodec>();
        services.AddSingleton<IJoinThrottle, JoinThrottle>();
        services.AddSingleton<IMemberActivityFeed, MemberActivityFeed>();
        services.AddSingleton<ISyncConnectionHandler, SyncConnectionHandler>();
        services.AddSingleton<IBotManager, BotManager>();
        services.AddSingleton<IConsoleInput>(new TextReaderConsoleInput(Console.In));
        services.AddSingleton<IConsoleCommandHandler, ConsoleCommandHandler>();
        services.AddSingleton<IConsoleCommandReader, ConsoleCommandReader>();
        services.AddHostedService<SyncTickService>();
        services.AddHostedService<ConsoleCommandService>();

        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        services.AddSingleton<ILoggerProvider>(provider =>
        {
            var directory = provider.GetRequiredService<IOptions<EchosyncServerOptions>>().Value.LogDirectory;
            if (string.IsNullOrWhiteSpace(directory))
                return NullLoggerProvider.Instance;
            var root = provider.GetRequiredService<IHostEnvironment>().ContentRootPath;
            return new DailyFileLoggerProvider(Path.Combine(root, directory), provider.GetRequiredService<TimeProvider>());
        });
    }

    private static void ConfigureKestrel(WebHostBuilderContext context, KestrelServerOptions kestrel)
    {
        var options = kestrel.ApplicationServices.GetRequiredService<IOptions<EchosyncServerOptions>>().Value;
        if (options.ListenAddress.Length == 0)
            kestrel.ListenAnyIP(options.Port);
        else
            kestrel.Listen(IPAddress.Parse(options.ListenAddress), options.Port);
    }

    private static void ConfigureForwardedHeaders(ForwardedHeadersOptions forwarded, IOptions<EchosyncServerOptions> echosync)
    {
        var options = echosync.Value;
        TryParseProxies(options.TrustedProxies, out var proxies, out var networks);
        forwarded.KnownProxies.Clear();
        forwarded.KnownIPNetworks.Clear();
        // With empty known lists the middleware trusts every sender, so no trusted proxy means no forwarding.
        forwarded.ForwardedHeaders = proxies.Count + networks.Count == 0 ? ForwardedHeaders.None : ForwardedHeaders.XForwardedFor;
        forwarded.ForwardLimit = options.ForwardLimit;
        foreach (var proxy in proxies)
            forwarded.KnownProxies.Add(proxy);
        foreach (var network in networks)
            forwarded.KnownIPNetworks.Add(network);
    }

    private static bool TryParseProxies(string value, out List<IPAddress> proxies, out List<System.Net.IPNetwork> networks)
    {
        proxies = [];
        networks = [];
        foreach (var entry in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (entry.Contains('/'))
            {
                if (!System.Net.IPNetwork.TryParse(entry, out var network))
                    return false;
                networks.Add(network);
            }
            else
            {
                if (!IPAddress.TryParse(entry, out var address))
                    return false;
                proxies.Add(address);
            }
        }
        return true;
    }
}

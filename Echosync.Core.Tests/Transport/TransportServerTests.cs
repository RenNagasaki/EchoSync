using Echosync.Core.Transport;
using Echosync.Data.Protocol;
using Echosync.Server.Hosting;
using Echosync.Server.Sync;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Echosync.Core.Tests.Transport;

public sealed class TransportServerTests
{
    [Fact]
    public async Task RealServer_HandshakeAndJoin_ThenLeaveRightBeforeDispose_RemovesTheMember()
    {
        await using var app = await StartServerAsync();
        var url = ServerUrl(app);
        using var leaving = new TransportHarness();
        using var observer = new TransportHarness();

        var leavingId = await ConnectAndJoinAsync(leaving, url);
        var observerId = await ConnectAndJoinAsync(observer, url);
        await observer.NextMessageAsync<MembersMessage>(m => m.Members.Count == 2);

        Assert.True(leaving.Transport.Send(new LeaveMessage()));
        leaving.Transport.Dispose();

        // Without the leave the server would keep the member as disconnected (resume window).
        var members = await observer.NextMessageAsync<MembersMessage>(m => m.Members.Count == 1);
        Assert.Equal(new MemberInfo(observerId, "", true), members.Members[0]);
        Assert.NotEqual(leavingId, observerId);
        Assert.False(leaving.Transport.TryDequeue(out _));
    }

    private static async Task<string> ConnectAndJoinAsync(TransportHarness harness, string url)
    {
        harness.Transport.Start(url);
        Assert.Equal(new TransportConnected(ServerVersion.Current), await harness.Transport.NextEventAsync());
        Assert.True(harness.Transport.Send(new JoinMessage("transport-test", "pw", "")));
        var joined = await harness.NextMessageAsync<JoinedMessage>();
        Assert.Equal("transport-test", joined.Channel);
        Assert.False(joined.Resumed);
        return joined.MemberId;
    }

    private static async Task<WebApplication> StartServerAsync()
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
        return app;
    }

    private static string ServerUrl(WebApplication app)
    {
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return $"http://127.0.0.1:{new Uri(address).Port}";
    }
}

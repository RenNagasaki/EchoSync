using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Hosting;

public class ConnectionRulesTests : IAsyncLifetime
{
    private TestServer server = null!;

    public async Task InitializeAsync() => server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await server.DisposeAsync();

    [Fact]
    public async Task Hello_WithProtocol1_AnswersProtocolMismatch_AndCloses1008()
    {
        using var client = await server.ConnectAsync();

        await client.SendAsync(new HelloMessage(1, "0.10.0.1"));
        var closed = await client.ReceiveCloseAsync();

        var error = Assert.IsType<ErrorMessage>(Assert.Single(closed.MessagesBefore));
        Assert.Equal(ErrorCode.ProtocolMismatch, error.Code);
        Assert.Equal(ProtocolCloseCodes.PolicyViolation, closed.Status);
    }

    [Fact]
    public async Task FirstMessageOtherThanHello_AnswersBadMessage_AndCloses1008()
    {
        using var client = await server.ConnectAsync();

        await client.SendAsync(new PingMessage());
        var closed = await client.ReceiveCloseAsync();

        var error = Assert.IsType<ErrorMessage>(Assert.Single(closed.MessagesBefore));
        Assert.Equal(ErrorCode.BadMessage, error.Code);
        Assert.Equal(ProtocolCloseCodes.PolicyViolation, closed.Status);
    }

    [Fact]
    public async Task LegacyMainEndpoint_ClosesWith1008_AndTheUpdateReason()
    {
        using var client = await server.ConnectAsync(ProtocolConstants.LegacyWebSocketPath);

        var closed = await client.ReceiveCloseAsync();

        Assert.Empty(closed.MessagesBefore);
        Assert.Equal(1008, closed.Status);
        Assert.Equal("Echosync protocol v2 required, update the plugin", closed.Description);
    }

    [Fact]
    public async Task BeforeJoin_OnlyHelloAndPingAreAccepted_OthersAnswerNotJoined_AndTheConnectionStaysOpen()
    {
        using var client = await server.ConnectAsync();
        await client.HelloAsync();

        await client.SendAsync(new ReadyMessage(0, LineKind.Line));
        var notJoined = await client.ReceiveAsync<ErrorMessage>();
        await client.SendAsync(new LeaveMessage());
        var leaveNotJoined = await client.ReceiveAsync<ErrorMessage>();
        await client.SendAsync(new PingMessage());
        var pong = await client.ReceiveAsync();
        await client.SendAsync(new HelloMessage(2, "1.0.0.0"));
        var welcome = await client.ReceiveAsync();

        Assert.Equal(ErrorCode.NotJoined, notJoined.Code);
        Assert.Equal(ErrorCode.NotJoined, leaveNotJoined.Code);
        Assert.Equal(new PongMessage(), pong);
        Assert.Equal(new WelcomeMessage(2, "2.0.0"), welcome);
    }

    [Theory]
    [InlineData("bad name")]
    [InlineData("")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    [InlineData("room\n")]
    public async Task Join_WithAnInvalidChannelName_AnswersInvalidChannel_AndTheConnectionStaysOpen(string channel)
    {
        using var client = await server.ConnectAsync();
        await client.HelloAsync();

        await client.SendAsync(new JoinMessage(channel, "pw", ""));
        var error = await client.ReceiveAsync<ErrorMessage>();
        var joined = await client.JoinAsync("abcdefghijklmnopqrstuvwxyz012345");

        Assert.Equal(ErrorCode.InvalidChannel, error.Code);
        Assert.Equal("abcdefghijklmnopqrstuvwxyz012345", joined.Channel);
        Assert.DoesNotContain(server.Engine.GetChannels(), c => c.Name == channel);
    }

    [Fact]
    public async Task Join_CutsTheDisplayName_To24Characters_AfterRemovingControlCharactersAndTrimming()
    {
        using var client = await server.ConnectAsync();
        await client.HelloAsync();

        var joined = await client.JoinAsync("room", displayName: "  \u0001ABCDEFGHIJKLMNOPQRSTUVWXYZ0123");
        var members = await client.ReceiveAsync<MembersMessage>();

        Assert.Equal([new MemberInfo(joined.MemberId, "ABCDEFGHIJKLMNOPQRSTUVWX", true)], members.Members);
    }

    [Fact]
    public async Task MessageOver4KiB_AfterJoin_AnswersBadMessage_AndTheConnectionStaysOpen()
    {
        using var client = await server.ConnectAsync();
        await client.HelloAndJoinAsync("room");
        await client.ReceiveAsync<MembersMessage>();

        await client.SendRawAsync("{\"type\":\"ping\",\"pad\":\"" + new string('x', 4100) + "\"}");
        var error = await client.ReceiveAsync<ErrorMessage>();
        await client.SendRawAsync("{\"type\":\"ping\",\"pad\":\"" + new string('x', 4096 - 24) + "\"}");
        var pong = await client.ReceiveAsync();

        Assert.Equal(ErrorCode.BadMessage, error.Code);
        Assert.Equal(new PongMessage(), pong);
    }

    [Fact]
    public async Task ServerMessageTypeFromAJoinedClient_AnswersBadMessage()
    {
        using var client = await server.ConnectAsync();
        await client.HelloAndJoinAsync("room");
        await client.ReceiveAsync<MembersMessage>();

        await client.SendAsync(new ReleaseMessage(0, LineKind.Line));
        var error = await client.ReceiveAsync<ErrorMessage>();

        Assert.Equal(ErrorCode.BadMessage, error.Code);
    }

    [Fact]
    public async Task Leave_ClosesWith1000_AndTheOtherMemberSeesItGone()
    {
        using var alice = await server.ConnectAsync();
        using var bob = await server.ConnectAsync();
        var aliceJoined = await alice.HelloAndJoinAsync("room", displayName: "Alice");
        await alice.ReceiveAsync<MembersMessage>();
        await bob.HelloAndJoinAsync("room", displayName: "Bob");
        await bob.ReceiveAsync<MembersMessage>();
        await alice.ReceiveAsync<MembersMessage>();

        await bob.SendAsync(new LeaveMessage());
        var closed = await bob.ReceiveCloseAsync();
        var members = await alice.ReceiveAsync<MembersMessage>();

        Assert.Empty(closed.MessagesBefore);
        Assert.Equal(ProtocolCloseCodes.Normal, closed.Status);
        Assert.Equal([new MemberInfo(aliceJoined.MemberId, "Alice", true)], members.Members);
    }

    [Fact]
    public async Task ServerShutdown_ClosesOpenConnectionsWith1001()
    {
        using var client = await server.ConnectAsync();
        await client.HelloAndJoinAsync("room");
        await client.ReceiveAsync<MembersMessage>();

        var stopping = server.StopAsync();
        var closed = await client.ReceiveCloseAsync();
        await stopping;

        Assert.Equal(ProtocolCloseCodes.ServerShutdown, closed.Status);
    }
}

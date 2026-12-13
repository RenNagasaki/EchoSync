using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Hosting;

public class ConnectionLifecycleTests
{
    [Fact]
    public async Task AClientThatStopsSending_IsClosedWith4000_AndResumesWithItsToken()
    {
        await using var server = await TestServer.StartAsync(new Dictionary<string, string?>
        {
            ["Echosync:IdleTimeout"] = "00:00:00.5",
        });
        using var first = await server.ConnectAsync();
        var joined = await first.HelloAndJoinAsync("room", displayName: "Alice");

        var closed = await first.ReceiveCloseAsync();
        using var second = await server.ConnectAsync();
        var resumed = await second.HelloAndJoinAsync("room", displayName: "Alice", resumeToken: joined.ResumeToken);
        var members = await second.ReceiveAsync<MembersMessage>();

        Assert.Equal(ProtocolCloseCodes.Idle, closed.Status);
        Assert.Equal(joined with { Resumed = true }, resumed);
        Assert.Equal([new MemberInfo(joined.MemberId, "Alice", true)], members.Members);
    }

    [Fact]
    public async Task ResumingWhileTheOldSocketIsOpen_ClosesTheOldOneWith4001()
    {
        await using var server = await TestServer.StartAsync();
        using var old = await server.ConnectAsync();
        var joined = await old.HelloAndJoinAsync("room", displayName: "Alice");
        await old.ReceiveAsync<MembersMessage>();

        using var replacement = await server.ConnectAsync();
        var resumed = await replacement.HelloAndJoinAsync("room", displayName: "Alice", resumeToken: joined.ResumeToken);
        var members = await replacement.ReceiveAsync<MembersMessage>();
        var closed = await old.ReceiveCloseAsync();
        await replacement.SendAsync(new PingMessage());
        var pong = await replacement.ReceiveAsync();

        Assert.Equal(joined with { Resumed = true }, resumed);
        Assert.Equal([new MemberInfo(joined.MemberId, "Alice", true)], members.Members);
        Assert.Equal(ProtocolCloseCodes.Replaced, closed.Status);
        Assert.Equal(new PongMessage(), pong);
        var channel = server.Engine.GetChannels().Single();
        Assert.Equal((1, 1), (channel.MemberCount, channel.ConnectedCount));
    }

    [Fact]
    public async Task SendQueueOverflow_ClosesThatConnectionWith4002()
    {
        await using var server = await TestServer.StartAsync(new Dictionary<string, string?>
        {
            ["Echosync:SendQueueCapacity"] = "4",
            ["Echosync:CloseTimeout"] = "00:01:00",
        });
        using var slow = await server.ConnectAsync();
        using var busy = await server.ConnectAsync();
        var slowJoined = await slow.HelloAndJoinAsync("room", displayName: "Slow");
        await slow.ReceiveAsync<MembersMessage>();
        await busy.HelloAndJoinAsync("room", displayName: "ABCDEFGHIJKLMNOPQRSTUVWX");
        await busy.ReceiveAsync<MembersMessage>();
        await slow.ReceiveAsync<MembersMessage>();
        await PlaceAtLineZero(slow);
        await PlaceAtLineZero(busy);
        await busy.ReceiveUntilAsync<GroupStateMessage>(g => g.Members.Count == 2);

        // The slow client stops reading; every line change of the busy client sends it a groupState until its queue overflows.
        MembersMessage? slowGone = null;
        for (var step = 1; slowGone is null; step++)
        {
            Assert.True(step < 1_000_000, "The slow connection was never closed.");
            await busy.SendAsync(new LineMessage(step % 2, LineKind.Line, "h"));
            while (true)
            {
                var message = await busy.ReceiveAsync();
                if (message is MembersMessage members && members.Members.Any(m => m.MemberId == slowJoined.MemberId && !m.Connected))
                    slowGone = members;
                if (message is GroupStateMessage)
                    break;
            }
        }
        var closed = await slow.ReceiveCloseAsync();

        Assert.Equal(ProtocolCloseCodes.SendQueueOverflow, closed.Status);
        Assert.Equal(2, slowGone.Members.Count);
    }

    private static async Task PlaceAtLineZero(TestClient client)
    {
        await client.SendAsync(new LocationMessage(1, 100, 0, 0, 0, 0));
        await client.SendAsync(new DialogueEnterMessage("npc:1", "event:1", "en"));
        await client.SendAsync(new LineMessage(0, LineKind.Line, "h"));
    }
}

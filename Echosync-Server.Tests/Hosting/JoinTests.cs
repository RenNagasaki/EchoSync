using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Hosting;

public class JoinTests
{
    [Fact]
    public async Task Join_WithAWrongPassword_AnswersAuthFailed_AndTheClientCanRetry()
    {
        await using var server = await TestServer.StartAsync();
        using var owner = await server.ConnectAsync();
        using var guest = await server.ConnectAsync();
        await owner.HelloAndJoinAsync("room", password: "right");

        await guest.HelloAsync();
        await guest.SendAsync(new JoinMessage("room", "wrong", ""));
        var error = await guest.ReceiveAsync<ErrorMessage>();
        var joined = await guest.JoinAsync("room", password: "right");

        Assert.Equal(ErrorCode.AuthFailed, error.Code);
        Assert.Equal("room", joined.Channel);
        Assert.Equal(2, server.Engine.GetChannels().Single().MemberCount);
    }

    [Fact]
    public async Task SixthFailedJoinWithinAMinute_FromOneAddress_AnswersRateLimited_AndTheConnectionStaysOpen()
    {
        await using var server = await TestServer.StartAsync();
        using var owner = await server.ConnectAsync();
        using var guest = await server.ConnectAsync();
        await owner.HelloAndJoinAsync("room", password: "right");
        await guest.HelloAsync();

        var codes = new List<ErrorCode>();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await guest.SendAsync(new JoinMessage("room", "wrong", ""));
            codes.Add((await guest.ReceiveAsync<ErrorMessage>()).Code);
        }
        await guest.SendAsync(new JoinMessage("room", "right", ""));
        var limited = await guest.ReceiveAsync<ErrorMessage>();
        await guest.SendAsync(new PingMessage());
        var pong = await guest.ReceiveAsync();

        Assert.Equal(Enumerable.Repeat(ErrorCode.AuthFailed, 5), codes);
        Assert.Equal(ErrorCode.RateLimited, limited.Code);
        Assert.Equal(new PongMessage(), pong);
        Assert.Equal(1, server.Engine.GetChannels().Single().MemberCount);
    }

    [Fact]
    public async Task BehindATrustedProxy_DistinctForwardedAddresses_DoNotLockEachOtherOut()
    {
        await using var server = await TestServer.StartAsync(new Dictionary<string, string?>
        {
            ["Echosync:TrustedProxies"] = "192.0.2.1, 127.0.0.1",
        });
        using var owner = await server.ConnectAsync();
        await owner.HelloAndJoinAsync("room", password: "right");
        using var attacker = await server.ConnectAsync(forwardedFor: "203.0.113.1");
        using var friend = await server.ConnectAsync(forwardedFor: "203.0.113.2");

        var attackerLimited = await FailFiveTimesThenJoin(attacker);
        await friend.HelloAsync();
        await friend.SendAsync(new JoinMessage("room", "wrong", ""));
        var friendError = await friend.ReceiveAsync<ErrorMessage>();
        var friendJoined = await friend.JoinAsync("room", password: "right");

        Assert.Equal(ErrorCode.RateLimited, attackerLimited.Code);
        Assert.Equal(ErrorCode.AuthFailed, friendError.Code);
        Assert.Equal("room", friendJoined.Channel);
    }

    [Theory]
    [InlineData("")]
    [InlineData("192.0.2.1, 198.51.100.0/24")]
    public async Task FromAnUntrustedSender_ForwardedAddressesAreIgnored_AndTheSocketAddressIsThrottled(string trustedProxies)
    {
        await using var server = await TestServer.StartAsync(new Dictionary<string, string?>
        {
            ["Echosync:TrustedProxies"] = trustedProxies,
        });
        using var owner = await server.ConnectAsync();
        await owner.HelloAndJoinAsync("room", password: "right");
        using var first = await server.ConnectAsync(forwardedFor: "203.0.113.1");
        using var second = await server.ConnectAsync(forwardedFor: "203.0.113.2");

        await FailFiveTimesThenJoin(first);
        await second.HelloAsync();
        await second.SendAsync(new JoinMessage("room", "right", ""));
        var secondError = await second.ReceiveAsync<ErrorMessage>();

        Assert.Equal(ErrorCode.RateLimited, secondError.Code);
    }

    [Fact]
    public async Task TwoClientsJoiningTheSameNewChannelConcurrently_EndInOneChannel()
    {
        await using var server = await TestServer.StartAsync();
        using var alice = await server.ConnectAsync();
        using var bob = await server.ConnectAsync();
        await alice.HelloAsync();
        await bob.HelloAsync();

        await Task.WhenAll(
            alice.SendAsync(new JoinMessage("fresh", "pw", "Alice")),
            bob.SendAsync(new JoinMessage("fresh", "pw", "Bob")));
        var aliceJoined = await alice.ReceiveAsync<JoinedMessage>();
        var bobJoined = await bob.ReceiveAsync<JoinedMessage>();
        var expected = new HashSet<string> { aliceJoined.MemberId, bobJoined.MemberId };
        var (aliceMembers, _) = await alice.ReceiveUntilAsync<MembersMessage>(m => m.Members.Count == 2);
        var (bobMembers, _) = await bob.ReceiveUntilAsync<MembersMessage>(m => m.Members.Count == 2);

        var channel = Assert.Single(server.Engine.GetChannels());
        Assert.Equal(("fresh", 2, 2), (channel.Name, channel.MemberCount, channel.ConnectedCount));
        Assert.NotEqual(aliceJoined.MemberId, bobJoined.MemberId);
        Assert.Equal(expected, aliceMembers.Members.Select(m => m.MemberId).ToHashSet());
        Assert.Equal(expected, bobMembers.Members.Select(m => m.MemberId).ToHashSet());
    }

    [Fact]
    public async Task TheCreatorsSettings_ReachLaterJoiners_WhoseOwnSettingsAreIgnored()
    {
        await using var server = await TestServer.StartAsync();
        using var creator = await server.ConnectAsync();
        using var later = await server.ConnectAsync();

        var created = await creator.HelloAndJoinAsync("room", settings: new ChannelSettings(CutsceneSkipMode.Synced));
        var joined = await later.HelloAndJoinAsync("room", settings: new ChannelSettings(CutsceneSkipMode.Free));
        using var withoutSettings = await server.ConnectAsync();
        var defaulted = await withoutSettings.HelloAndJoinAsync("other");

        Assert.Equal(new ChannelSettings(CutsceneSkipMode.Synced), created.Settings);
        Assert.Equal(new ChannelSettings(CutsceneSkipMode.Synced), joined.Settings);
        Assert.Equal(new ChannelSettings(CutsceneSkipMode.Free), defaulted.Settings);
    }

    private static async Task<ErrorMessage> FailFiveTimesThenJoin(TestClient client)
    {
        await client.HelloAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await client.SendAsync(new JoinMessage("room", "wrong", ""));
            Assert.Equal(ErrorCode.AuthFailed, (await client.ReceiveAsync<ErrorMessage>()).Code);
        }
        await client.SendAsync(new JoinMessage("room", "right", ""));
        return await client.ReceiveAsync<ErrorMessage>();
    }
}

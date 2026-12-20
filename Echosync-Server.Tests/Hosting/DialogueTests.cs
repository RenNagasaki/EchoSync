using Echosync.Data.Protocol;
using Echosync.Server.Bot;
using Echosync.Server.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Echosync.Server.Tests.Hosting;

public class DialogueTests : IAsyncLifetime
{
    private TestServer server = null!;

    public async Task InitializeAsync() => server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await server.DisposeAsync();

    [Fact]
    public async Task TwoClients_CompleteAThreeLineDialogueInSync()
    {
        using var alice = await server.ConnectAsync();
        using var bob = await server.ConnectAsync();
        var aliceId = (await alice.HelloAndJoinAsync("room", displayName: "Alice")).MemberId;
        await alice.ReceiveAsync<MembersMessage>();
        var bobId = (await bob.HelloAndJoinAsync("room", displayName: "Bob")).MemberId;
        await bob.ReceiveAsync<MembersMessage>();
        await alice.ReceiveAsync<MembersMessage>();
        await EnterDialogue(alice);
        await EnterDialogue(bob);

        for (var line = 0; line < 3; line++)
        {
            var index = line;
            await alice.SendAsync(new LineMessage(index, LineKind.Line, $"h{index}"));
            await bob.SendAsync(new LineMessage(index, LineKind.Line, $"h{index}"));
            await alice.ReceiveUntilAsync<GroupStateMessage>(g => g.LineIndex == index && g.Members.Count == 2);
            await bob.ReceiveUntilAsync<GroupStateMessage>(g => g.LineIndex == index && g.Members.Count == 2);

            await alice.SendAsync(new ReadyMessage(index, LineKind.Line));
            var aliceWaiting = await alice.ReceiveAsync<GroupStateMessage>();
            var bobSeesAliceReady = await bob.ReceiveAsync<GroupStateMessage>();
            await bob.SendAsync(new ReadyMessage(index, LineKind.Line));
            var aliceRelease = await alice.ReceiveAsync();
            var bobRelease = await bob.ReceiveAsync();

            var expectedWaiting = new[] { (aliceId, true), (bobId, false) };
            Assert.Equal(expectedWaiting, ReadyFlags(aliceWaiting));
            Assert.Equal(expectedWaiting, ReadyFlags(bobSeesAliceReady));
            Assert.Equal(new ReleaseMessage(index, LineKind.Line), aliceRelease);
            Assert.Equal(new ReleaseMessage(index, LineKind.Line), bobRelease);
        }
    }

    [Fact]
    public async Task Bot_FollowsTheFirstMemberInADialogue_AndReadiesAfterIt()
    {
        var console = server.Services.GetRequiredService<IConsoleCommandHandler>();
        using var alice = await server.ConnectAsync();
        var aliceId = (await alice.HelloAndJoinAsync("room", displayName: "Alice")).MemberId;
        await alice.ReceiveAsync<MembersMessage>();

        console.Execute("bot room pw 0");
        var withBot = await alice.ReceiveAsync<MembersMessage>();
        var botId = Assert.Single(withBot.Members, m => m.MemberId != aliceId).MemberId;
        await EnterDialogue(alice);

        var releases = new List<ProtocolMessage>();
        for (var line = 0; line < 2; line++)
        {
            var index = line;
            await alice.SendAsync(new LineMessage(index, LineKind.Line, $"h{index}"));
            await alice.ReceiveUntilAsync<GroupStateMessage>(g =>
                g.LineIndex == index && g.Members.Any(m => m.MemberId == botId && !m.Ready));
            await alice.SendAsync(new ReadyMessage(index, LineKind.Line));
            releases.Add((await alice.ReceiveUntilAsync<ReleaseMessage>()).Message);
        }
        console.Execute("botoff");
        var (afterBotOff, _) = await alice.ReceiveUntilAsync<MembersMessage>();

        Assert.Equal(new MemberInfo(botId, SyncBot.DisplayName, true), withBot.Members.Single(m => m.MemberId == botId));
        Assert.Equal([new ReleaseMessage(0, LineKind.Line), new ReleaseMessage(1, LineKind.Line)], releases);
        Assert.Equal([new MemberInfo(aliceId, "Alice", true)], afterBotOff.Members);
    }

    [Fact]
    public async Task Bot_MirrorsTheSkipPromptCutsceneAndSkipReady_OfItsTarget()
    {
        var console = server.Services.GetRequiredService<IConsoleCommandHandler>();
        using var alice = await server.ConnectAsync();
        var aliceId = (await alice.HelloAndJoinAsync("room", displayName: "Alice", settings: new ChannelSettings(CutsceneSkipMode.Synced))).MemberId;
        console.Execute("bot room pw 0");
        var (withBot, _) = await alice.ReceiveUntilAsync<MembersMessage>(m => m.Members.Count == 2);
        var botId = Assert.Single(withBot.Members, m => m.MemberId != aliceId).MemberId;
        await EnterDialogue(alice);
        await alice.SendAsync(new LineMessage(0, LineKind.Line, "h0"));
        await alice.ReceiveUntilAsync<GroupStateMessage>(g => g.Members.Any(m => m.MemberId == botId));

        await alice.SendAsync(new CutsceneMessage(true));
        await alice.SendAsync(new SkipPromptMessage(true));
        var (botInVote, _) = await alice.ReceiveUntilAsync<GroupStateMessage>(g =>
            g.Kind == LineKind.Skip && g.Members.Count == 2);
        await alice.SendAsync(new ReadyMessage(0, LineKind.Skip));
        var (release, _) = await alice.ReceiveUntilAsync<ReleaseMessage>();
        console.Execute("botoff");

        Assert.Contains(botInVote.Members, member => member.MemberId == botId);
        Assert.Equal(new ReleaseMessage(0, LineKind.Skip), release);
    }

    [Fact]
    public async Task SkipPromptAndCutscene_AreRouted_AndTheWatcherGetsTheSkipState()
    {
        using var alice = await server.ConnectAsync();
        using var bob = await server.ConnectAsync();
        var aliceId = (await alice.HelloAndJoinAsync("room", displayName: "Alice", settings: new ChannelSettings(CutsceneSkipMode.Synced))).MemberId;
        var bobId = (await bob.HelloAndJoinAsync("room", displayName: "Bob")).MemberId;
        await EnterDialogue(alice);
        await EnterDialogue(bob);

        await alice.SendAsync(new CutsceneMessage(true));
        await bob.SendAsync(new SkipPromptMessage(true));
        var (aliceSkipState, before) = await alice.ReceiveUntilAsync<GroupStateMessage>(g => g.Kind == LineKind.Skip);

        Assert.DoesNotContain(before, m => m is ErrorMessage);
        Assert.Equal(-1, aliceSkipState.LineIndex);
        Assert.Equal([(bobId, false), (aliceId, false)], ReadyFlags(aliceSkipState));
        Assert.Empty(aliceSkipState.Others!);
    }

    private static async Task EnterDialogue(TestClient client)
    {
        await client.SendAsync(new LocationMessage(1, 100, 0, 10, 0, 10));
        await client.SendAsync(new DialogueEnterMessage("npc:1", "event:1", "en"));
    }

    private static (string, bool)[] ReadyFlags(GroupStateMessage state) =>
        state.Members.Select(m => (m.MemberId, m.Ready)).ToArray();
}

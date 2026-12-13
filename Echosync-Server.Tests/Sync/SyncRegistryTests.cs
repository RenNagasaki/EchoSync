using Echosync.Data.Protocol;
using Echosync.Server.Sync;

namespace Echosync.Server.Tests.Sync;

public class SyncRegistryTests
{
    private readonly SyncTestHarness h = new();

    [Fact]
    public void Join_CreatesTheChannel_AndAnnouncesMembersToEveryone()
    {
        var first = h.Join("a");
        var second = h.Join("b");

        Assert.Equal(["a joined room a resumed=False skip=Free", "a members [a:a:C]"], h.Describe(first.Outputs));
        Assert.Equal(
        [
            "b joined room b resumed=False skip=Free",
            "a members [a:a:C b:b:C]",
            "b members [a:a:C b:b:C]",
        ], h.Describe(second.Outputs));
        Assert.NotEqual(first.MemberId, second.MemberId);
    }

    [Fact]
    public void Join_WithWrongPassword_FailsWithAuthFailed_AndAddsNobody()
    {
        h.Join("a", password: "right");

        var result = h.Join("b", password: "wrong");

        Assert.Equal(ErrorCode.AuthFailed, result.Failure?.Code);
        Assert.Null(result.MemberId);
        Assert.Empty(result.Outputs);
        Assert.Equal(1, h.Engine.GetChannels().Single().MemberCount);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void Join_PasswordOutsideOneTo64Characters_FailsWithAuthFailed(int length, bool accepted)
    {
        var result = h.Join("a", password: new string('p', length));

        Assert.Equal(accepted ? null : ErrorCode.AuthFailed, result.Failure?.Code);
        Assert.Equal(accepted ? 1 : 0, h.Engine.GetChannels().Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bad name")]
    [InlineData("room/1")]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456")]
    public void Join_InvalidChannelName_FailsWithInvalidChannel(string channel)
    {
        var result = h.Join("a", channel: channel);

        Assert.Equal(ErrorCode.InvalidChannel, result.Failure?.Code);
        Assert.Empty(h.Engine.GetChannels());
    }

    [Fact]
    public void Join_ResumeTokenOfAnotherChannel_JoinsAsNewMember()
    {
        h.Join("a", channel: "one");
        var token = h.Token("a");

        var result = h.Join("b", channel: "two", resumeToken: token);

        Assert.False(result.Resumed);
        Assert.Equal(["b joined two b resumed=False skip=Free", "b members [b:b:C]"], h.Describe(result.Outputs));
    }

    [Fact]
    public void Join_ResumeWithWrongPassword_FailsWithAuthFailed()
    {
        h.Join("a", password: "right");
        h.Engine.Disconnect(h.Client("a"));

        var result = h.Join("a2", password: "wrong", resumeToken: h.Token("a"));

        Assert.Equal(ErrorCode.AuthFailed, result.Failure?.Code);
        Assert.Equal(0, h.Engine.GetChannels().Single().ConnectedCount);
    }

    [Fact]
    public void Join_NormalizesTheDisplayName()
    {
        h.Join("a", displayName: "  Ali\u0007ce  ");
        var result = h.Join("b", displayName: new string('x', 30));

        Assert.Equal($"b members [a:Alice:C b:{new string('x', 24)}:C]", h.Describe(result.Outputs[2]));
    }

    [Fact]
    public void Join_CreatingWithoutSettings_UsesFreeCutsceneSkip()
    {
        var result = h.Join("a");

        Assert.Equal(new ChannelSettings(CutsceneSkipMode.Free), ((JoinedMessage)result.Outputs[0].Message).Settings);
        Assert.Equal(CutsceneSkipMode.Free, h.Engine.GetChannels().Single().Settings.CutsceneSkip);
    }

    [Fact]
    public void Join_FromAJoinedClient_SwitchesChannels_LeavingTheOldOne()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("a", 1);
        var bClient = h.Client("b");
        var oldId = h.Id("b");

        var result = h.Engine.Join(bClient, new JoinMessage("other", "pw2", "b"));

        Assert.True(result.Succeeded);
        Assert.False(result.Resumed);
        Assert.NotEqual(oldId, result.MemberId);
        Assert.Equal(
        [
            "a members [a:a:C]",
            "a release 1 Line",
            $"{result.MemberId} joined other {result.MemberId} resumed=False skip=Free",
            $"{result.MemberId} members [{result.MemberId}:b:C]",
        ], h.Describe(result.Outputs));
        Assert.Equal(
            [("other", 1, 1), ("room", 1, 1)],
            h.Engine.GetChannels().Select(c => (c.Name, c.MemberCount, c.ConnectedCount)));
    }

    [Theory]
    [InlineData("room2", "wrong", ErrorCode.AuthFailed)]
    [InlineData("room2", "", ErrorCode.AuthFailed)]
    [InlineData("bad name", "pw", ErrorCode.InvalidChannel)]
    public void Join_FromAJoinedClient_FailingSwitch_KeepsTheOldChannelUnchanged(string channel, string password, ErrorCode expected)
    {
        h.Join("x", channel: "room2", password: "right");
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);

        var result = h.Engine.Join(h.Client("b"), new JoinMessage(channel, password, "b"));
        var stillThere = h.Ready("b", 1);

        Assert.Equal(expected, result.Failure?.Code);
        Assert.Empty(result.Outputs);
        Assert.Equal(
        [
            "a groupState 1 Line [a:-C b:RC] nearby=0 hold=none",
            "b groupState 1 Line [a:-C b:RC] nearby=0 hold=none",
        ], h.Describe(stillThere));
        Assert.Equal(
            [("room", 2, 2), ("room2", 1, 1)],
            h.Engine.GetChannels().Select(c => (c.Name, c.MemberCount, c.ConnectedCount)));
    }

    [Fact]
    public void Join_FromAJoinedClient_TargetRemovedAndRecreatedDuringTheSwitch_KeepsTheOldChannel()
    {
        var hasher = new HookedPasswordHasher(new Pbkdf2PasswordHasher(iterations: 1));
        var race = new SyncTestHarness(passwordHasher: hasher);
        race.Join("t", channel: "target", password: "pw-target");
        race.Engine.Disconnect(race.Client("t"));
        race.JoinAll("a", "b");
        race.PlaceInDialogue("a", 1);
        race.PlaceInDialogue("b", 1);
        race.Clock.Advance(TimeSpan.FromSeconds(119));
        hasher.OnNextVerify = () =>
        {
            race.Clock.Advance(TimeSpan.FromSeconds(1));
            race.Tick();
            race.Join("x", channel: "target", password: "other");
        };

        var result = race.Engine.Join(race.Client("b"), new JoinMessage("target", "pw-target", "b"));
        var stillThere = race.Ready("b", 1);

        Assert.Equal(ErrorCode.AuthFailed, result.Failure?.Code);
        Assert.Empty(result.Outputs);
        Assert.Equal(
        [
            "a groupState 1 Line [a:-C b:RC] nearby=0 hold=none",
            "b groupState 1 Line [a:-C b:RC] nearby=0 hold=none",
        ], race.Describe(stillThere));
        Assert.Equal(
            [("room", 2, 2), ("target", 1, 1)],
            race.Engine.GetChannels().Select(c => (c.Name, c.MemberCount, c.ConnectedCount)));
    }

    [Fact]
    public void Join_FromAJoinedClient_ToItsOwnChannel_ActsAsResumeOfTheSameMember()
    {
        h.JoinAll("a", "b");
        h.PlaceInDialogue("a", 1);
        h.PlaceInDialogue("b", 1);
        h.Ready("b", 1);

        var result = h.Engine.Join(h.Client("b"), new JoinMessage("room", "pw", "b"));

        Assert.True(result.Resumed);
        Assert.Equal(h.Id("b"), result.MemberId);
        Assert.Null(result.ReplacedClient);
        Assert.Equal(
        [
            "b joined room b resumed=True skip=Free",
            "a members [a:a:C b:b:C]",
            "b members [a:a:C b:b:C]",
            "b groupState 1 Line [a:-C b:RC] nearby=0 hold=none",
        ], h.Describe(result.Outputs));
        Assert.Equal(("room", 2, 2), h.Engine.GetChannels().Select(c => (c.Name, c.MemberCount, c.ConnectedCount)).Single());
    }

    [Fact]
    public void Join_FromAJoinedClient_ToItsOwnChannelWithWrongPassword_FailsAndChangesNothing()
    {
        h.JoinAll("a", "b");

        var result = h.Engine.Join(h.Client("b"), new JoinMessage("room", "wrong", "b"));

        Assert.Equal(ErrorCode.AuthFailed, result.Failure?.Code);
        Assert.Equal(("room", 2, 2), h.Engine.GetChannels().Select(c => (c.Name, c.MemberCount, c.ConnectedCount)).Single());
    }

    [Fact]
    public async Task ConcurrentJoins_ToTheSameNewChannel_EndInOneChannel()
    {
        const int joiners = 8;
        var engine = new SyncEngine(new ManualClock(SyncTestHarness.Start), new Pbkdf2PasswordHasher(iterations: 1), new SyncEngineOptions());
        using var barrier = new Barrier(joiners);

        var tasks = Enumerable.Range(0, joiners).Select(i => Task.Factory.StartNew(() =>
        {
            barrier.SignalAndWait();
            return engine.Join(new RecordingClient(), new JoinMessage("fresh", "pw", $"m{i}", new ChannelSettings(CutsceneSkipMode.Synced)));
        }, TaskCreationOptions.LongRunning)).ToArray();
        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.True(r.Succeeded));
        Assert.Equal(("fresh", joiners, joiners), engine.GetChannels().Select(c => (c.Name, c.MemberCount, c.ConnectedCount)).Single());
        Assert.Equal(joiners, results.Select(r => r.MemberId).Distinct().Count());
    }
}

internal sealed class HookedPasswordHasher(IPasswordHasher inner) : IPasswordHasher
{
    public Action? OnNextVerify { get; set; }

    public PasswordHash Hash(string password) => inner.Hash(password);

    public bool Verify(string password, PasswordHash stored)
    {
        var hook = OnNextVerify;
        OnNextVerify = null;
        var verified = inner.Verify(password, stored);
        hook?.Invoke();
        return verified;
    }
}

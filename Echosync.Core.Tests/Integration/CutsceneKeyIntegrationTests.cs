using Echosync.Core.Identity;
using Echosync.Core.Identity.Cutscene;
using Echosync.Core.Sync;
using Echosync.Core.Tests.Identity.Cutscene;
using Echosync.Core.Tests.Support;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Integration;

public sealed class CutsceneKeyIntegrationTests
{
    private const string HeroRow = "quest/005/ManWil005_00550/62";
    private const string YesRow = "quest/005/ManWil005_00550/63";

    private static LinePosition Line(int index) => new(index, LineKind.Line);

    // Texts as echodata's DialogueText.Normalize leaves them, the player's name replaced by <pc>.
    private readonly FakeCutsceneTextIndex index = new FakeCutsceneTextIndex()
        .Exact("<pc>, du bist eine Heldin.", HeroRow)
        .Exact("<pc>, du bist ein Held.", HeroRow)
        .Exact("Ja.", YesRow);

    private CutsceneRowKeyResolver Resolver() =>
        new(new SwitchableIndexSource(index), new TestClock(), new SilentLog());

    [Fact]
    public async Task GenderDependentLinePair_SharesTheLineKey_AndIsReleasedTogether()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alys = cluster.AddClient("Alys", lastName: "Example", cutsceneRowKeys: Resolver());
        var bram = cluster.AddClient("Bram", lastName: "Example", cutsceneRowKeys: Resolver());
        await cluster.ConnectAllAsync();
        cluster.EnterAll();

        Assert.Equal(0, alys.Talk("Alys Example, du bist eine Heldin."));
        Assert.Equal(0, bram.Talk("Bram, du bist ein Held."));
        await cluster.AdvanceTogetherAsync(alys, bram);

        var alysLine = Assert.Single(alys.SentLines);
        var bramLine = Assert.Single(bram.SentLines);
        Assert.Equal(new LineIdentity().LineKey(HeroRow, 0), alysLine.LineKey);
        Assert.Equal(alysLine.LineKey, bramLine.LineKey);
        Assert.NotEqual(alysLine.TextHash, bramLine.TextHash);
        Assert.Equal([Line(0)], alys.Releases);
        Assert.Equal([Line(0)], bram.Releases);
    }

    [Fact]
    public async Task LineKeyedOnlyOnOneClient_WithDifferentTexts_SplitsIntoOneGroupEach()
    {
        await using var cluster = await IntegrationCluster.StartAsync();
        var alys = cluster.AddClient("Alys", lastName: "Example", cutsceneRowKeys: Resolver());
        var bram = cluster.AddClient("Bram", lastName: "Example", cutsceneRowKeys: Resolver());
        await cluster.ConnectAllAsync();
        cluster.EnterAll();
        alys.Talk("Alys, du bist eine Heldin.");
        bram.Talk("Bram, du bist ein Held.");
        await cluster.AdvanceTogetherAsync(alys, bram);

        Assert.Equal(1, alys.Talk("Ja."));
        Assert.Equal(1, bram.Talk("Nein."));
        Assert.NotNull(alys.SentLines[^1].LineKey);
        Assert.Null(bram.SentLines[^1].LineKey);
        OtherParticipantInfo[] bramApart = [new(bram.MemberId, "Bram", Connected: true, Released: false, LineIndex: 1)];
        OtherParticipantInfo[] alysApart = [new(alys.MemberId, "Alys", Connected: true, Released: false, LineIndex: 1)];
        await cluster.UntilAsync(
            () => alys.State.OwnGroup?.Others.SequenceEqual(bramApart) == true
                && bram.State.OwnGroup?.Others.SequenceEqual(alysApart) == true,
            "alys and bram on line 1 in separate groups");
        Assert.Equal([alys.MemberId], alys.OwnGroupMemberIds);
        Assert.Equal([bram.MemberId], bram.OwnGroupMemberIds);

        Assert.Equal(AdvanceDecision.Hold, alys.Client.RequestAdvance());
        await cluster.UntilAsync(() => alys.Releases.Count == 2, "alys's release");
        Assert.Equal([Line(0), Line(1)], alys.Releases);
        Assert.Equal([Line(0)], bram.Releases);

        Assert.Equal(AdvanceDecision.Hold, bram.Client.RequestAdvance());
        await cluster.UntilAsync(() => bram.Releases.Count == 2, "bram's release");
        Assert.Equal([Line(0), Line(1)], bram.Releases);
    }
}

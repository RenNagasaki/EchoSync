using Echosync.Core.Identity.Cutscene;
using Echosync.Core.Tests.Support;
using Echosync.Core.Tests.Sync;

namespace Echosync.Core.Tests.Identity.Cutscene;

public class CutsceneRowKeyResolverTests
{
    private const string Quest62 = "quest/005/ManWil005_00550/62";
    private const string Quest63 = "quest/005/ManWil005_00550/63";
    private const string Quest64 = "quest/005/ManWil005_00550/64";
    private const string OtherQuest = "quest/006/ManWil006_00600/12";
    private const string Cutscene14 = "cut_scene/020/VoiceMan_02000/14";
    private const string Cutscene15 = "cut_scene/020/VoiceMan_02000/15";
    private const string DefaultTalk = "DefaultTalk/590600/0";

    private readonly FakeCutsceneTextIndex index = new();
    private readonly SwitchableIndexSource source;
    private readonly RecordingLog log = new();
    private readonly CutsceneRowKeyResolver resolver;

    public CutsceneRowKeyResolverTests()
    {
        source = new SwitchableIndexSource(index);
        resolver = new CutsceneRowKeyResolver(source, new TestClock(), log);
    }

    [Fact]
    public void ExactUniqueHit_ReturnsKey()
    {
        index.Exact("I am the Wandering Minstrel.", Quest62);

        Assert.Equal(Quest62, resolver.Resolve("I am the Wandering Minstrel."));
    }

    [Fact]
    public void ExactMiss_UniquePageHit_ReturnsKey()
    {
        index.Page("The first half of a long row.", Quest63);

        Assert.Equal(Quest63, resolver.Resolve("The first half of a long row."));
    }

    [Fact]
    public void ContinuationBox_ResolvedByIntersectionWithPreviousPageHits()
    {
        index.Page("Box one.", Quest62, Quest63)
            .Page("Box two.", Quest63, Cutscene14, OtherQuest);

        Assert.Null(resolver.Resolve("Box one."));
        Assert.Equal(Quest63, resolver.Resolve("Box two."));
    }

    [Fact]
    public void ContinuationBox_WithoutPreviousBox_StaysAmbiguous()
    {
        index.Page("Box two.", Quest63, Cutscene14, OtherQuest);

        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void PickedPageHit_CarriesOverToNextBox()
    {
        index.Page("Box one.", Cutscene14)
            .Page("Box two.", Cutscene14, Quest62, OtherQuest);

        Assert.Equal(Cutscene14, resolver.Resolve("Box one."));
        Assert.Equal(Cutscene14, resolver.Resolve("Box two."));
    }

    [Fact]
    public void ExactHit_DoesNotSeedContinuation()
    {
        index.Exact("A whole row.", Quest62)
            .Page("Box two.", Quest62, Quest63, Cutscene14);

        Assert.Equal(Quest62, resolver.Resolve("A whole row."));
        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void ExactHit_ClearsContinuationOfEarlierBox()
    {
        index.Page("Box one.", Quest62, Quest63)
            .Exact("A whole row.", DefaultTalk)
            .Page("Box two.", Quest63, Cutscene14, OtherQuest);

        resolver.Resolve("Box one.");
        Assert.Equal(DefaultTalk, resolver.Resolve("A whole row."));
        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void NpcKeyedLine_ClearsContinuation()
    {
        index.Page("Box one.", Quest62, Quest63)
            .Page("Box two.", Quest63, Cutscene14, OtherQuest);

        resolver.Resolve("Box one.");
        resolver.ObserveNpcRowKey(DefaultTalk);

        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void ChoiceLine_ClearsContinuation()
    {
        index.Page("Box one.", Quest62, Quest63)
            .Page("Box two.", Quest63, Cutscene14, OtherQuest);

        resolver.Resolve("Box one.");
        resolver.ObserveChoice();

        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void ChoiceLine_KeepsSheetPath()
    {
        index.Exact("Shared line.", Quest62, Cutscene14);

        resolver.ObserveNpcRowKey(Quest63);
        resolver.ObserveChoice();

        Assert.Equal(Quest62, resolver.Resolve("Shared line."));
    }

    [Fact]
    public void SeveralHits_NarrowedBySheetPathOfNpcKey()
    {
        index.Exact("Shared line.", Cutscene14, Quest62, OtherQuest);

        resolver.ObserveNpcRowKey(Quest64);

        Assert.Equal(Quest62, resolver.Resolve("Shared line."));
    }

    [Fact]
    public void SeveralHits_NarrowedBySheetPathOfCutsceneKey()
    {
        index.Exact("Opening line.", Cutscene15)
            .Exact("Shared line.", Cutscene14, Quest62, OtherQuest);

        Assert.Equal(Cutscene15, resolver.Resolve("Opening line."));
        Assert.Equal(Cutscene14, resolver.Resolve("Shared line."));
    }

    [Fact]
    public void TwoHitsInSheetPath_ReturnsNoKey()
    {
        index.Exact("Shared line.", Quest62, Quest63, Cutscene14);

        resolver.ObserveNpcRowKey(Quest64);

        Assert.Null(resolver.Resolve("Shared line."));
    }

    [Fact]
    public void SeveralHits_WithoutSheetPath_ReturnsNoKey()
    {
        index.Exact("Shared line.", Quest62, Cutscene14);

        Assert.Null(resolver.Resolve("Shared line."));
    }

    [Fact]
    public void DuplicateKeysInOneHitList_CountOnce()
    {
        index.Exact("Repeated.", Quest62, Quest62)
            .Page("Box.", Cutscene14, Cutscene14);

        Assert.Equal(Quest62, resolver.Resolve("Repeated."));
        Assert.Equal(Cutscene14, resolver.Resolve("Box."));
    }

    [Fact]
    public void DefaultTalkNpcKey_DoesNotNarrowQuestKeys()
    {
        index.Exact("Shared line.", Quest62, OtherQuest);

        resolver.ObserveNpcRowKey(DefaultTalk);

        Assert.Null(resolver.Resolve("Shared line."));
    }

    [Fact]
    public void EmptyText_ReturnsNoKey()
    {
        index.Exact("", Quest62).Page("", Quest62);

        Assert.Null(resolver.Resolve(""));
    }

    [Fact]
    public void EmptyText_ClearsContinuation()
    {
        index.Page("Box one.", Quest62, Quest63)
            .Page("Box two.", Quest63, Cutscene14, OtherQuest);

        resolver.Resolve("Box one.");
        resolver.Resolve("");

        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void IndexPending_ReturnsNoKey()
    {
        var build = new TaskCompletionSource<ICutsceneTextIndex>(TaskCreationOptions.None);
        using var holder = new CutsceneTextIndexHolder(build.Task, log);
        var pending = new CutsceneRowKeyResolver(holder, new TestClock(), log);
        index.Exact("Line.", Quest62);

        Assert.Null(pending.Resolve("Line."));
    }

    [Fact]
    public void IndexFaulted_ReturnsNoKey()
    {
        var build = new TaskCompletionSource<ICutsceneTextIndex>(TaskCreationOptions.None);
        using var holder = new CutsceneTextIndexHolder(build.Task, log);
        var faulted = new CutsceneRowKeyResolver(holder, new TestClock(), log);
        build.SetException(new InvalidDataException("broken sheet"));

        Assert.Null(faulted.Resolve("Line."));
    }

    [Fact]
    public void IndexCancelled_ReturnsNoKey()
    {
        var build = new TaskCompletionSource<ICutsceneTextIndex>(TaskCreationOptions.None);
        using var holder = new CutsceneTextIndexHolder(build.Task, log);
        var cancelled = new CutsceneRowKeyResolver(holder, new TestClock(), log);
        build.SetCanceled();

        Assert.Null(cancelled.Resolve("Line."));
    }

    [Fact]
    public void IndexBecomesReadyBetweenLines_SecondLineKeyed()
    {
        var build = new TaskCompletionSource<ICutsceneTextIndex>(TaskCreationOptions.None);
        using var holder = new CutsceneTextIndexHolder(build.Task, log);
        var late = new CutsceneRowKeyResolver(holder, new TestClock(), log);
        index.Exact("Line one.", Quest62).Exact("Line two.", Quest63);

        Assert.Null(late.Resolve("Line one."));
        build.SetResult(index);
        Assert.Equal(Quest63, late.Resolve("Line two."));
    }

    [Fact]
    public void IndexMissingForOneLine_DropsContinuation()
    {
        index.Page("Box one.", Quest62, Quest63)
            .Page("Box two.", Quest63, Cutscene14, OtherQuest);

        resolver.Resolve("Box one.");
        source.Current = null;
        Assert.Null(resolver.Resolve("Box two."));
        source.Current = index;

        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void Reset_DropsContinuationAndSheetPath()
    {
        index.Page("Box one.", Quest62, Quest63)
            .Page("Box two.", Quest63, Cutscene14, OtherQuest)
            .Exact("Shared line.", Quest62, Cutscene14);

        resolver.ObserveNpcRowKey(Quest64);
        resolver.Resolve("Box one.");
        resolver.Reset();

        Assert.Null(resolver.Resolve("Box two."));
        Assert.Null(resolver.Resolve("Shared line."));
    }

    [Fact]
    public void ManyPageHits_DoNotSeedContinuation()
    {
        var many = Enumerable.Range(0, 33).Select(i => $"quest/007/Many_00700/{i}").ToArray();
        index.Page("Common box.", many)
            .Page("Box two.", many[5], Cutscene14);

        Assert.Null(resolver.Resolve("Common box."));
        Assert.Null(resolver.Resolve("Box two."));
    }

    [Fact]
    public void ThirtyTwoPageHits_SeedContinuation()
    {
        var hits = Enumerable.Range(0, 32).Select(i => $"quest/007/Many_00700/{i}").ToArray();
        index.Page("Common box.", hits)
            .Page("Box two.", hits[5], Cutscene14);

        Assert.Null(resolver.Resolve("Common box."));
        Assert.Equal(hits[5], resolver.Resolve("Box two."));
    }

    [Fact]
    public void Resolve_LogsCountsOnlyNeverTheText()
    {
        index.Page("Secret box one.", Quest62, Quest63)
            .Page("Secret box two.", Quest63, Cutscene14, OtherQuest);

        resolver.Resolve("Secret box one.");
        resolver.Resolve("Secret box two.");

        Assert.Equal(
        [
            "DEBUG Resolve: exact=0 page=2 cont=0 picked=no ms=0",
            "DEBUG Resolve: exact=0 page=3 cont=2 picked=yes ms=0",
        ], log.Lines);
    }
}

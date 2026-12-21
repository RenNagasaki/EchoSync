using Echosync.Core.Identity;
using Echosync.Core.Identity.Cutscene;
using Echosync.Core.Sync;
using Echosync.Core.Tests.Identity.Cutscene;
using Echosync.Core.Tests.Support;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Sync;

public class SyncClientCutsceneKeyTests
{
    private const string Quest62 = "quest/005/ManWil005_00550/62";
    private const string Quest63 = "quest/005/ManWil005_00550/63";
    private const string OtherQuest = "quest/006/ManWil006_00600/12";
    private const string Cutscene14 = "cut_scene/020/VoiceMan_02000/14";

    private static readonly LineCandidate NpcRow = new("quest/000/Sheet/1", "Row A text");

    private readonly FakeCutsceneTextIndex index = new();

    private SyncClientHarness InDialogue()
    {
        var resolver = new CutsceneRowKeyResolver(new SwitchableIndexSource(index), new TestClock(), new RecordingLog());
        var h = new SyncClientHarness(cutsceneRowKeys: resolver);
        h.ConnectAndJoin();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ClearSent();
        return h;
    }

    [Fact]
    public void NpcRowKey_WinsOverTheIndexKey()
    {
        index.Exact("Row A text", Cutscene14);
        using var h = InDialogue();

        h.ShowTalk("Row A text", NpcRow);

        Assert.Equal([new LineMessage(0, LineKind.Line, "H:Row A text", "K:quest/000/Sheet/1#0")], h.Sent);
        Assert.Contains("INFO ShowLine: line 0 Line key=K:quest/000/Sheet/1#0 source=npc joined=True", h.Log.Lines);
    }

    [Fact]
    public void TalkLineWithoutNpcKey_SendsTheLineKeyOfTheIndexKey()
    {
        index.Exact("Alys, you are a hero.", Quest62);
        using var h = InDialogue();

        h.ShowTalk("  Alys, you are a hero. ");

        Assert.Equal([new LineMessage(0, LineKind.Line, "H:Alys, you are a hero.", $"K:{Quest62}#0")], h.Sent);
        Assert.Contains($"INFO ShowLine: line 0 Line key=K:{Quest62}#0 source=cutscene joined=True", h.Log.Lines);
    }

    [Fact]
    public void TalkLineWithoutAnyKey_LogsSourceNone()
    {
        using var h = InDialogue();

        h.ShowTalk("Unknown text.");

        Assert.Equal([new LineMessage(0, LineKind.Line, "H:Unknown text.")], h.Sent);
        Assert.Contains("INFO ShowLine: line 0 Line key=- source=none joined=True", h.Log.Lines);
    }

    [Fact]
    public void ChoiceLineWithoutNpcKey_SendsNoLineKey_EvenWhenTheIndexKnowsTheOption()
    {
        index.Exact("Yes.", Quest62).Exact("No.", Quest63);
        using var h = InDialogue();

        h.Client.ShowLine(new LineInput(LineKind.Choice, ["Yes.", "No."], []));

        Assert.Equal([new LineMessage(0, LineKind.Choice, "H:Yes.|No.")], h.Sent);
    }

    [Fact]
    public void AmbiguousIndexHit_ResolvesToTheSheetOfThePreviousNpcRowKey()
    {
        index.Exact("Ambiguous.", "quest/000/Sheet/7", Cutscene14);
        using var h = InDialogue();

        h.ShowTalk("Row A text", NpcRow);
        h.ShowTalk("Ambiguous.");

        Assert.Equal(new LineMessage(1, LineKind.Line, "H:Ambiguous.", "K:quest/000/Sheet/7#0"), h.Sent[^1]);
    }

    [Fact]
    public void ContinuationBox_InTheSameDialogue_ResolvesByIntersection()
    {
        index.Page("Box one.", Quest62, Quest63).Page("Box two.", Quest63, Cutscene14, OtherQuest);
        using var h = InDialogue();

        h.ShowTalk("Box one.");
        h.ShowTalk("Box two.");

        Assert.Equal(
            [
                new LineMessage(0, LineKind.Line, "H:Box one."),
                new LineMessage(1, LineKind.Line, "H:Box two.", $"K:{Quest63}#0"),
            ],
            h.Sent);
    }

    [Fact]
    public void ContinuationBox_AfterExitAndEnter_NoLongerResolvesByIntersection()
    {
        index.Page("Box one.", Quest62, Quest63).Page("Box two.", Quest63, Cutscene14, OtherQuest);
        using var h = InDialogue();

        h.ShowTalk("Box one.");
        h.Client.ExitDialogue();
        h.Client.EnterDialogue(SyncClientHarness.Dialogue);
        h.ShowTalk("Box two.");

        Assert.Equal(new LineMessage(0, LineKind.Line, "H:Box two."), h.Sent[^1]);
    }
}

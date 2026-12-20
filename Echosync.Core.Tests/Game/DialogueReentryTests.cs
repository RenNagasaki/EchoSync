using Echosync.Core.Game;

namespace Echosync.Core.Tests.Game;

public class DialogueReentryTests
{
    private static ReentryInput Input(
        string readEventKey = "event:none",
        bool wasInCutscene = false,
        bool inCutscene = false,
        bool lineReported = true,
        bool talkVisible = true,
        string readNpcKey = "npc:1002947") =>
        new("event:none", readEventKey, wasInCutscene, inCutscene, lineReported, talkVisible, "npc:1002947", readNpcKey);

    [Fact]
    public void NothingChanged_None() =>
        Assert.Equal(ReentryReason.None, DialogueReentry.Decide(Input()));

    [Fact]
    public void ChangedEventKey_EventChanged_BeforeAnyOtherReason() =>
        Assert.Equal(ReentryReason.EventChanged,
            DialogueReentry.Decide(Input(readEventKey: "event:66045", inCutscene: true, lineReported: false, readNpcKey: "npc:none")));

    [Fact]
    public void CutsceneFlagTurnsOn_AfterLines_CutsceneStarted() =>
        Assert.Equal(ReentryReason.CutsceneStarted, DialogueReentry.Decide(Input(wasInCutscene: false, inCutscene: true)));

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void CutsceneGoingOnOrEnding_None(bool wasInCutscene, bool inCutscene) =>
        Assert.Equal(ReentryReason.None, DialogueReentry.Decide(Input(wasInCutscene: wasInCutscene, inCutscene: inCutscene)));

    [Fact]
    public void NoLineYet_ChangedNpcAtTheFirstTalkBox_SpeakerAtFirstTalk() =>
        Assert.Equal(ReentryReason.SpeakerAtFirstTalk,
            DialogueReentry.Decide(Input(wasInCutscene: true, inCutscene: true, lineReported: false, readNpcKey: "npc:none")));

    [Fact]
    public void AfterALine_ChangedNpc_None() =>
        Assert.Equal(ReentryReason.None, DialogueReentry.Decide(Input(lineReported: true, readNpcKey: "npc:none")));

    [Fact]
    public void NoLineYet_SameNpcOrNoTalkBox_None()
    {
        Assert.Equal(ReentryReason.None, DialogueReentry.Decide(Input(lineReported: false)));
        Assert.Equal(ReentryReason.None, DialogueReentry.Decide(Input(lineReported: false, talkVisible: false, readNpcKey: "npc:none")));
    }
}

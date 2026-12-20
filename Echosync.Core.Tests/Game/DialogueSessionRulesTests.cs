using Echosync.Core.Game;

namespace Echosync.Core.Tests.Game;

public class DialogueSessionRulesTests
{
    private readonly DialogueSessionRules _rules = new();

    private static DialogueSessionInput Input(
        bool questEvent = false,
        bool cutSceneEvent = false,
        bool inEvent = false,
        bool watchingCutscene = false,
        bool summoningBell = false,
        bool talkVisible = false,
        bool talkTeardown = false,
        bool choiceVisible = false,
        bool skipPromptVisible = false,
        bool hasTarget = false,
        bool targetHasMarker = false,
        bool onlySpecialNpcs = false) =>
        new(questEvent, cutSceneEvent, inEvent, watchingCutscene, summoningBell, talkVisible, talkTeardown,
            choiceVisible, skipPromptVisible, hasTarget, targetHasMarker, onlySpecialNpcs);

    private static readonly DialogueSessionInput Talking = Input(questEvent: true, talkVisible: true);
    private static readonly DialogueSessionInput Idle = Input();

    [Fact]
    public void Start_InQuestEventWithTalkVisible_WithoutTarget()
    {
        Assert.Equal(DialogueSessionSignal.Start, _rules.Update(Talking));
        Assert.True(_rules.InSession);
    }

    [Theory]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void Start_InAnyEventConditionWithTalkVisible(bool cutSceneEvent, bool inEvent, bool watching, bool quest) =>
        Assert.Equal(DialogueSessionSignal.Start,
            _rules.Update(Input(quest, cutSceneEvent, inEvent, watching, talkVisible: true)));

    [Fact]
    public void Start_ChoiceVisibleWithoutTalk() =>
        Assert.Equal(DialogueSessionSignal.Start, _rules.Update(Input(questEvent: true, choiceVisible: true)));

    [Fact]
    public void Start_SkipPromptVisibleDuringCutscene() =>
        Assert.Equal(DialogueSessionSignal.Start,
            _rules.Update(Input(cutSceneEvent: true, watchingCutscene: true, skipPromptVisible: true)));

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Start_CutsceneFlagAloneWithoutTalk(bool cutSceneEvent, bool watching)
    {
        Assert.Equal(DialogueSessionSignal.Start, _rules.Update(Input(cutSceneEvent: cutSceneEvent, watchingCutscene: watching)));
        Assert.True(_rules.InSession);
    }

    [Fact]
    public void Start_Cutscene_IgnoresTheOnlySpecialNpcsFilter() =>
        Assert.Equal(DialogueSessionSignal.Start,
            _rules.Update(Input(questEvent: true, cutSceneEvent: true, hasTarget: true, onlySpecialNpcs: true)));

    [Fact]
    public void NoStart_CutsceneFlagAtTheSummoningBell() =>
        Assert.Equal(DialogueSessionSignal.None, _rules.Update(Input(cutSceneEvent: true, summoningBell: true)));

    [Fact]
    public void NoStart_ChoiceOrSkipPromptWithoutEventCondition()
    {
        Assert.Equal(DialogueSessionSignal.None, _rules.Update(Input(choiceVisible: true)));
        Assert.Equal(DialogueSessionSignal.None, _rules.Update(Input(skipPromptVisible: true)));
    }

    [Fact]
    public void NoStart_InEventWithoutTalkOutsideCutscene()
    {
        Assert.Equal(DialogueSessionSignal.None, _rules.Update(Input(inEvent: true)));
        Assert.False(_rules.InSession);
    }

    [Fact]
    public void NoStart_TalkVisibleWithoutEventCondition() =>
        Assert.Equal(DialogueSessionSignal.None, _rules.Update(Input(talkVisible: true)));

    [Fact]
    public void NoStart_WhileTalkTearsDown() =>
        Assert.Equal(DialogueSessionSignal.None,
            _rules.Update(Input(questEvent: true, talkVisible: true, talkTeardown: true)));

    [Fact]
    public void NoStart_AtSummoningBell() =>
        Assert.Equal(DialogueSessionSignal.None,
            _rules.Update(Input(inEvent: true, summoningBell: true, talkVisible: true)));

    [Fact]
    public void OnlySpecialNpcs_TargetWithoutMarker_DoesNotStart() =>
        Assert.Equal(DialogueSessionSignal.None,
            _rules.Update(Input(questEvent: true, talkVisible: true, hasTarget: true, onlySpecialNpcs: true)));

    [Fact]
    public void OnlySpecialNpcs_TargetWithMarker_Starts() =>
        Assert.Equal(DialogueSessionSignal.Start,
            _rules.Update(Input(questEvent: true, talkVisible: true, hasTarget: true, targetHasMarker: true,
                onlySpecialNpcs: true)));

    [Fact]
    public void OnlySpecialNpcs_WithoutTarget_AlwaysStarts() =>
        Assert.Equal(DialogueSessionSignal.Start,
            _rules.Update(Input(questEvent: true, talkVisible: true, onlySpecialNpcs: true)));

    [Fact]
    public void OnlySpecialNpcsOff_TargetWithoutMarker_Starts() =>
        Assert.Equal(DialogueSessionSignal.Start,
            _rules.Update(Input(questEvent: true, talkVisible: true, hasTarget: true)));

    [Fact]
    public void InSession_TalkHiddenWhileEventContinues_StaysInSession()
    {
        _rules.Update(Talking);
        for (var i = 0; i < 30; i++)
            Assert.Equal(DialogueSessionSignal.None, _rules.Update(Input(questEvent: true)));
        Assert.True(_rules.InSession);
    }

    [Fact]
    public void End_AfterTenFramesWithoutEventCondition()
    {
        _rules.Update(Talking);
        for (var i = 1; i < DialogueSessionRules.EndDebounceFrames; i++)
            Assert.Equal(DialogueSessionSignal.None, _rules.Update(Idle));

        Assert.Equal(DialogueSessionSignal.End, _rules.Update(Idle));
        Assert.False(_rules.InSession);
        Assert.Equal(10, DialogueSessionRules.EndDebounceFrames);
    }

    [Fact]
    public void End_DebounceRestartsWhenEventConditionReturns()
    {
        _rules.Update(Talking);
        for (var i = 0; i < 9; i++)
            _rules.Update(Idle);
        Assert.Equal(DialogueSessionSignal.None, _rules.Update(Input(inEvent: true)));

        for (var i = 0; i < 9; i++)
            Assert.Equal(DialogueSessionSignal.None, _rules.Update(Idle));
        Assert.Equal(DialogueSessionSignal.End, _rules.Update(Idle));
    }

    [Fact]
    public void End_TalkTeardownWithoutEventCondition_EndsAtOnce()
    {
        _rules.Update(Talking);
        Assert.Equal(DialogueSessionSignal.End, _rules.Update(Input(talkTeardown: true)));
        Assert.False(_rules.InSession);
    }

    [Fact]
    public void TalkTeardownDuringEvent_DoesNotEnd() =>
        Assert.Equal(DialogueSessionSignal.None, StartThen(Input(questEvent: true, talkTeardown: true)));

    [Fact]
    public void SummoningBellDuringSession_CountsAsNoEvent()
    {
        _rules.Update(Talking);
        for (var i = 0; i < 9; i++)
            _rules.Update(Input(inEvent: true, summoningBell: true));
        Assert.Equal(DialogueSessionSignal.End, _rules.Update(Input(inEvent: true, summoningBell: true)));
    }

    [Fact]
    public void InSession_TargetChange_DoesNotEndUnderOnlySpecialNpcs() =>
        Assert.Equal(DialogueSessionSignal.None,
            StartThen(Input(questEvent: true, talkVisible: true, hasTarget: true, onlySpecialNpcs: true)));

    [Fact]
    public void AfterEnd_NextDialogueStartsAgain()
    {
        _rules.Update(Talking);
        _rules.Update(Input(talkTeardown: true));
        Assert.Equal(DialogueSessionSignal.Start, _rules.Update(Talking));
    }

    [Fact]
    public void Reset_EndsSessionSilently()
    {
        _rules.Update(Talking);
        _rules.Reset();
        Assert.False(_rules.InSession);
        Assert.Equal(DialogueSessionSignal.Start, _rules.Update(Talking));
    }

    private DialogueSessionSignal StartThen(DialogueSessionInput next)
    {
        Assert.Equal(DialogueSessionSignal.Start, _rules.Update(Talking));
        return _rules.Update(next);
    }
}

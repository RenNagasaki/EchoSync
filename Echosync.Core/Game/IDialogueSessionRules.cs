namespace Echosync.Core.Game;

public interface IDialogueSessionRules
{
    bool InSession { get; }

    // Called once per framework update.
    DialogueSessionSignal Update(DialogueSessionInput input);

    void Reset();
}

public enum DialogueSessionSignal
{
    None,
    Start,
    End,
}

public sealed record DialogueSessionInput(
    bool OccupiedInQuestEvent,
    bool OccupiedInCutSceneEvent,
    bool OccupiedInEvent,
    bool WatchingCutscene,
    bool OccupiedSummoningBell,
    bool TalkVisible,
    bool TalkTeardown,
    bool ChoiceVisible,
    bool SkipPromptVisible,
    bool HasTarget,
    bool TargetHasMarker,
    bool OnlySpecialNpcs);

namespace Echosync.Core.Game;

public sealed class DialogueSessionRules : IDialogueSessionRules
{
    public const int EndDebounceFrames = 10;

    private int _framesWithoutEvent;

    public bool InSession { get; private set; }

    public DialogueSessionSignal Update(DialogueSessionInput input)
    {
        var inEvent = !input.OccupiedSummoningBell
                      && (input.OccupiedInQuestEvent || input.OccupiedInCutSceneEvent
                          || input.OccupiedInEvent || input.WatchingCutscene);

        return InSession ? UpdateInSession(input, inEvent) : UpdateOutsideSession(input, inEvent);
    }

    public void Reset()
    {
        InSession = false;
        _framesWithoutEvent = 0;
    }

    private DialogueSessionSignal UpdateOutsideSession(DialogueSessionInput input, bool inEvent)
    {
        // A cutscene alone is a session, so members watching it wait for a synced skip before the first Talk box.
        var inCutscene = input.OccupiedInCutSceneEvent || input.WatchingCutscene;
        if (!inEvent || (!inCutscene && !PassesNpcFilter(input)))
            return DialogueSessionSignal.None;

        var dialogueShown = (input.TalkVisible && !input.TalkTeardown) || input.ChoiceVisible || input.SkipPromptVisible || inCutscene;
        if (!dialogueShown)
            return DialogueSessionSignal.None;

        InSession = true;
        _framesWithoutEvent = 0;
        return DialogueSessionSignal.Start;
    }

    private DialogueSessionSignal UpdateInSession(DialogueSessionInput input, bool inEvent)
    {
        if (inEvent)
        {
            _framesWithoutEvent = 0;
            return DialogueSessionSignal.None;
        }

        _framesWithoutEvent++;
        if (!input.TalkTeardown && _framesWithoutEvent < EndDebounceFrames)
            return DialogueSessionSignal.None;

        Reset();
        return DialogueSessionSignal.End;
    }

    // Target-less dialogues always sync; the filter only applies when a target exists.
    private static bool PassesNpcFilter(DialogueSessionInput input) =>
        !input.OnlySpecialNpcs || !input.HasTarget || input.TargetHasMarker;
}

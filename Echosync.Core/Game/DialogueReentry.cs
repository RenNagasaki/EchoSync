namespace Echosync.Core.Game;

public enum ReentryReason
{
    None,
    EventChanged,
    CutsceneStarted,
    SpeakerAtFirstTalk,
}

public sealed record ReentryInput(
    string CurrentEventKey,
    string ReadEventKey,
    bool WasInCutscene,
    bool InCutscene,
    bool LineReported,
    bool TalkVisible,
    string CurrentNpcKey,
    string ReadNpcKey);

// Every client re-enters at the same point, so the line counters of the members stay aligned.
public static class DialogueReentry
{
    public static ReentryReason Decide(ReentryInput input)
    {
        if (!string.Equals(input.CurrentEventKey, input.ReadEventKey, StringComparison.Ordinal))
            return ReentryReason.EventChanged;

        // Cutscenes carry no event id, and an event like a cutscene replay menu keeps the session open between them.
        if (input.InCutscene && !input.WasInCutscene)
            return ReentryReason.CutsceneStarted;

        // A cutscene can start the session before the speaker is known; the first Talk box names it.
        if (!input.LineReported && input.TalkVisible && !string.Equals(input.CurrentNpcKey, input.ReadNpcKey, StringComparison.Ordinal))
            return ReentryReason.SpeakerAtFirstTalk;

        return ReentryReason.None;
    }
}

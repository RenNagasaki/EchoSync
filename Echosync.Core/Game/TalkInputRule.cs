namespace Echosync.Core.Game;

public static class TalkInputRule
{
    public const int ConfirmInputId = 1;
    public const int CancelInputId = 3;

    // Esc on Talk opens the skip prompt in a skippable cutscene, but outside one it advances Talk (measured 2026-12-17).
    public static bool IsAdvance(int inputId, bool inCutscene) =>
        inputId == ConfirmInputId || (inputId == CancelInputId && !inCutscene);
}

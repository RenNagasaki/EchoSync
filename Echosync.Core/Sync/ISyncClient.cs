namespace Echosync.Core.Sync;

public interface ISyncClient : IDisposable
{
    SyncClientState State { get; }

    event Action? StateChanged;

    event Action<LinePosition>? AdvanceReleased;

    void Connect(ChannelOptions options);

    void Disconnect();

    void Pump();

    void UpdateLocation(LocationSnapshot? location);

    void EnterDialogue(DialogueInfo dialogue);

    int ShowLine(LineInput line);

    AdvanceDecision RequestAdvance();

    void CancelHold();

    bool ContinueWithoutWaiting();

    void ExitDialogue();

    void OpenSkipPrompt();

    void CloseSkipPrompt();

    void SetCutscene(bool active);

    AdvanceDecision RequestSkip();
}

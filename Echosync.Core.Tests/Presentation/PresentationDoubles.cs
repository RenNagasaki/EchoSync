using Echosync.Core.Presentation;
using Echosync.Core.Sync;

namespace Echosync.Core.Tests.Presentation;

internal sealed class RecordingSyncClient : ISyncClient
{
    public List<string> Calls { get; } = [];

    public List<ChannelOptions> Connects { get; } = [];

    public SyncClientState State { get; set; } = SyncClientState.Initial;

    public event Action? StateChanged
    {
        add { }
        remove { }
    }

    public event Action<LinePosition>? AdvanceReleased
    {
        add { }
        remove { }
    }

    public void Connect(ChannelOptions options)
    {
        Calls.Add(nameof(Connect));
        Connects.Add(options);
    }

    public void Disconnect() => Calls.Add(nameof(Disconnect));

    public void Pump() => Calls.Add(nameof(Pump));

    public void UpdateLocation(LocationSnapshot? location) => Calls.Add(nameof(UpdateLocation));

    public void EnterDialogue(DialogueInfo dialogue) => Calls.Add(nameof(EnterDialogue));

    public int ShowLine(LineInput line)
    {
        Calls.Add(nameof(ShowLine));
        return 0;
    }

    public AdvanceDecision RequestAdvance()
    {
        Calls.Add(nameof(RequestAdvance));
        return AdvanceDecision.Proceed;
    }

    public void CancelHold() => Calls.Add(nameof(CancelHold));

    public bool ContinueWithoutWaiting()
    {
        Calls.Add(nameof(ContinueWithoutWaiting));
        return false;
    }

    public void ExitDialogue() => Calls.Add(nameof(ExitDialogue));

    public void OpenSkipPrompt() => Calls.Add(nameof(OpenSkipPrompt));

    public void CloseSkipPrompt() => Calls.Add(nameof(CloseSkipPrompt));

    public void SetCutscene(bool active) => Calls.Add($"{nameof(SetCutscene)}({active})");

    public AdvanceDecision RequestSkip()
    {
        Calls.Add(nameof(RequestSkip));
        return AdvanceDecision.Proceed;
    }

    public void Dispose() => Calls.Add(nameof(Dispose));
}

internal sealed class InMemorySettingsStore(ConnectionSettings stored, bool enabled = true) : IConnectionSettingsStore
{
    public event Action? StoredReplaced;

    public bool Enabled { get; set; } = enabled;

    public ConnectionSettings Stored { get; private set; } = stored;

    public void Replace(ConnectionSettings settings)
    {
        Stored = settings;
        StoredReplaced?.Invoke();
    }

    public int SaveCount { get; private set; }

    public void Save(ConnectionSettings settings)
    {
        Stored = settings;
        SaveCount++;
    }
}

using System;
using Echosync.Core.Identity;

namespace Echosync.Game;

// EventId is the raw handler id (EventId.Id) the eventKey was built from; 0 when no event state held one.
public sealed record DialogueContext(string NpcKey, string EventKey, uint EventId, string Language, LocalCharacterName Character);

public interface IDialogueSessionTracker : IDisposable
{
    DialogueContext? Current { get; }

    // Raised after the client entered the dialogue (also for a new eventKey within a running session).
    event Action<DialogueContext>? DialogueEntered;

    event Action? DialogueEnded;

    // Called once per framework update, before the line adapters.
    void Update();
}

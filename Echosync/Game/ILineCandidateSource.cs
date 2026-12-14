using System.Collections.Generic;
using Echosync.Core.Identity;

namespace Echosync.Game;

public interface ILineCandidateSource
{
    // Candidate rows of the dialogue's event, cached per eventKey; empty when the event has no known text sheet.
    IReadOnlyList<LineCandidate> GetCandidates(DialogueContext dialogue);
}

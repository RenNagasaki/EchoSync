using System.Collections.Generic;
using Echosync.Core.Identity;

namespace Echosync.Game;

public interface ILineCandidateSource
{
    // Candidate rows of the speaking NPC, cached per NPC, language and character; empty when no NPC is known.
    IReadOnlyList<LineCandidate> GetCandidates(DialogueContext dialogue);
}

using Echosync.Core.Sync;

namespace Echosync.Core.Game;

// Watches the Talk box after the synthetic advance that follows a release.
public interface IReleasedAdvanceCheck
{
    void Start(LinePosition released, string speaker, string text);

    void Cancel();

    // True once when the box still shows the released line after the retry delay.
    bool ShouldRetry(LinePosition? currentPosition, string speaker, string text);
}

namespace Echosync.Core.Game;

public interface ITalkLineDetector
{
    // advancedSinceLastLine: an advance input reached the game after the last reported line.
    bool IsNewLine(string speaker, string text, bool advancedSinceLastLine);

    void Reset();
}

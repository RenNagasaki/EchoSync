namespace Echosync.Core.Game;

public sealed class TalkLineDetector : ITalkLineDetector
{
    private string? _lastSpeaker;
    private string? _lastText;

    public bool IsNewLine(string speaker, string text, bool advancedSinceLastLine)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var changed = _lastText is null
                      || !string.Equals(_lastText, text, StringComparison.Ordinal)
                      || !string.Equals(_lastSpeaker, speaker, StringComparison.Ordinal);
        if (!changed && !advancedSinceLastLine)
            return false;

        _lastSpeaker = speaker;
        _lastText = text;
        return true;
    }

    public void Reset()
    {
        _lastSpeaker = null;
        _lastText = null;
    }
}

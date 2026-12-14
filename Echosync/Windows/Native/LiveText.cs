using KamiToolKit.UI.Nodes;

namespace Echosync.Windows.Native;

// A TextNode whose text is written only when it changed; null hides it.
public sealed class LiveText
{
    private string? _shown;
    private bool _initialized;

    public LiveText(TextNode node)
    {
        Node = node;
    }

    public TextNode Node { get; }

    // Returns true when the visibility changed, so the caller can lay the list out again.
    // The visibility is written after the text: setting the text of a hidden, empty TextNode shows it again.
    public bool Set(string? text)
    {
        if (_initialized && text == _shown)
            return false;

        var wasVisible = _initialized && _shown is not null;
        _initialized = true;
        _shown = text;
        Node.String = text ?? string.Empty;
        Node.IsVisible = text is not null;
        return wasVisible != (text is not null);
    }
}

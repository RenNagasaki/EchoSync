using Echosync.Core.Sync;

namespace Echosync.Game;

// One suppressed advance input per adapter. A release is only taken on a later framework update,
// never inside the ATK event or draw callback that raised it.
public sealed class PendingAdvance
{
    private LinePosition? _position;
    private bool _released;

    public bool IsPending => _position is not null;

    public void Hold(LinePosition position)
    {
        if (_position == position)
            return;

        _position = position;
        _released = false;
    }

    public void OnReleased(LinePosition position)
    {
        if (_position == position)
            _released = true;
    }

    public void Drop()
    {
        _position = null;
        _released = false;
    }

    // True once when the release arrived and the client still stands on the held position.
    public bool TakeRelease(LinePosition? currentPosition)
    {
        if (!_released || _position is not { } held)
            return false;

        Drop();
        return currentPosition == held;
    }
}

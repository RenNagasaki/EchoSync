using Echosync.Core.Sync;

namespace Echosync.Core.Game;

// A click that lands while the Talk text is still being typed only completes the text, so the
// released advance can leave the box on the released line.
public sealed class ReleasedAdvanceCheck : IReleasedAdvanceCheck
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(750);

    private readonly TimeProvider _time;
    private Watch? _watch;

    public ReleasedAdvanceCheck(TimeProvider time)
    {
        _time = time;
    }

    public void Start(LinePosition released, string speaker, string text) =>
        _watch = new Watch(released, speaker, text, _time.GetUtcNow() + RetryDelay);

    public void Cancel() => _watch = null;

    public bool ShouldRetry(LinePosition? currentPosition, string speaker, string text)
    {
        if (_watch is not { } watch)
            return false;

        if (currentPosition != watch.Released
            || !string.Equals(speaker, watch.Speaker, StringComparison.Ordinal)
            || !string.Equals(text, watch.Text, StringComparison.Ordinal))
        {
            _watch = null;
            return false;
        }

        if (_time.GetUtcNow() < watch.RetryAt)
            return false;

        _watch = null;
        return true;
    }

    private sealed record Watch(LinePosition Released, string Speaker, string Text, DateTimeOffset RetryAt);
}

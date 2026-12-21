namespace Echosync.Core.Identity.Cutscene;

public sealed class CutsceneRowKeyResolver(ICutsceneTextIndexSource source, TimeProvider time, ICoreLog log)
    : ICutsceneRowKeyResolver
{
    private const int MaxContinuationKeys = 32;

    private HashSet<string> continuation = new(StringComparer.Ordinal);
    private string? lastSheetPath;

    public string? Resolve(string normalizedText)
    {
        var index = source.Current;
        if (string.IsNullOrEmpty(normalizedText) || index is null)
        {
            continuation.Clear();
            return null;
        }

        var started = time.GetTimestamp();
        var previousCount = continuation.Count;
        var exact = Distinct(index.FindExact(normalizedText));
        var pageCount = 0;
        string? picked;
        if (exact.Count > 0)
        {
            picked = Pick(exact);
            continuation.Clear();
        }
        else
        {
            var page = Distinct(index.FindPage(normalizedText));
            pageCount = page.Count;
            var candidates = page;
            if (continuation.Count > 0)
            {
                var intersection = page.Where(continuation.Contains).ToList();
                if (intersection.Count > 0)
                    candidates = intersection;
            }

            picked = Pick(candidates);
            continuation = picked is not null
                ? new HashSet<string>([picked], StringComparer.Ordinal)
                : page.Count <= MaxContinuationKeys
                    ? new HashSet<string>(page, StringComparer.Ordinal)
                    : new HashSet<string>(StringComparer.Ordinal);
        }

        if (picked is not null)
            lastSheetPath = SheetPath(picked);

        var elapsed = (long)time.GetElapsedTime(started).TotalMilliseconds;
        log.Debug(
            nameof(Resolve),
            $"exact={exact.Count} page={pageCount} cont={previousCount} picked={(picked is null ? "no" : "yes")} ms={elapsed}");
        return picked;
    }

    public void ObserveNpcRowKey(string rowKey)
    {
        lastSheetPath = SheetPath(rowKey);
        continuation.Clear();
    }

    public void ObserveChoice() => continuation.Clear();

    public void Reset()
    {
        continuation.Clear();
        lastSheetPath = null;
    }

    private string? Pick(List<string> keys)
    {
        if (keys.Count == 1)
            return keys[0];
        if (keys.Count == 0 || lastSheetPath is null)
            return null;

        var inSheet = keys.Where(k => SheetPath(k) == lastSheetPath).ToList();
        return inSheet.Count == 1 ? inSheet[0] : null;
    }

    private static List<string> Distinct(IReadOnlyList<string> keys) => keys.Distinct(StringComparer.Ordinal).ToList();

    private static string? SheetPath(string rowKey)
    {
        var slash = rowKey.LastIndexOf('/');
        return slash < 0 ? null : rowKey[..slash];
    }
}

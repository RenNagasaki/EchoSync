namespace Echosync.Core.Sync;

// Counts separate runs of a row key since the dialogue start or the last choice. Consecutive boxes of one row share a run, because the
// box count of a row differs per language; a line without a key leaves the current run open.
internal sealed class LineOccurrenceTracker
{
    private readonly Dictionary<string, int> runCounts = new(StringComparer.Ordinal);
    private string? currentRowKey;

    public void Reset()
    {
        runCounts.Clear();
        currentRowKey = null;
    }

    public int Next(string rowKey)
    {
        if (string.Equals(rowKey, currentRowKey, StringComparison.Ordinal))
            return runCounts[rowKey] - 1;

        currentRowKey = rowKey;
        runCounts.TryGetValue(rowKey, out var earlierRuns);
        runCounts[rowKey] = earlierRuns + 1;
        return earlierRuns;
    }
}

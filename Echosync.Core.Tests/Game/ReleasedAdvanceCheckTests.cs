using Echosync.Core.Game;
using Echosync.Core.Sync;
using Echosync.Core.Tests.Support;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Game;

public class ReleasedAdvanceCheckTests
{
    private static readonly LinePosition Line4 = new(4, LineKind.Line);
    private static readonly TimeSpan JustBefore = ReleasedAdvanceCheck.RetryDelay - TimeSpan.FromMilliseconds(1);

    private readonly TestClock _clock = new();
    private readonly ReleasedAdvanceCheck _check;

    public ReleasedAdvanceCheckTests()
    {
        _check = new ReleasedAdvanceCheck(_clock);
    }

    [Fact]
    public void WithoutStart_NeverRetries()
    {
        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.False(_check.ShouldRetry(Line4, "Lehrmeister", "Text"));
    }

    [Fact]
    public void UnchangedBox_RetriesOnlyAfterTheDelay()
    {
        _check.Start(Line4, "Lehrmeister", "Text");

        _clock.Advance(JustBefore);
        Assert.False(_check.ShouldRetry(Line4, "Lehrmeister", "Text"));

        _clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(_check.ShouldRetry(Line4, "Lehrmeister", "Text"));
    }

    [Fact]
    public void Retry_HappensOnce()
    {
        _check.Start(Line4, "Lehrmeister", "Text");
        _clock.Advance(ReleasedAdvanceCheck.RetryDelay);
        _check.ShouldRetry(Line4, "Lehrmeister", "Text");

        _clock.Advance(TimeSpan.FromSeconds(5));

        Assert.False(_check.ShouldRetry(Line4, "Lehrmeister", "Text"));
    }

    public static TheoryData<int?, string, string> MovedOn => new()
    {
        { 4, "Lehrmeister", "Next text" },
        { 4, "Other speaker", "Text" },
        { 5, "Lehrmeister", "Text" },
        { null, "Lehrmeister", "Text" },
    };

    [Theory]
    [MemberData(nameof(MovedOn))]
    public void BoxOrPositionMovedOn_StopsWatching(int? lineIndex, string speaker, string text)
    {
        _check.Start(Line4, "Lehrmeister", "Text");
        var position = lineIndex is { } index ? new LinePosition(index, LineKind.Line) : (LinePosition?)null;

        Assert.False(_check.ShouldRetry(position, speaker, text));
        _clock.Advance(ReleasedAdvanceCheck.RetryDelay);
        Assert.False(_check.ShouldRetry(Line4, "Lehrmeister", "Text"));
    }

    [Fact]
    public void ChoiceOnTheSameIndex_IsNotTheReleasedLine()
    {
        _check.Start(Line4, "Lehrmeister", "Text");
        _clock.Advance(ReleasedAdvanceCheck.RetryDelay);

        Assert.False(_check.ShouldRetry(new LinePosition(4, LineKind.Choice), "Lehrmeister", "Text"));
    }

    [Fact]
    public void Cancel_StopsWatching()
    {
        _check.Start(Line4, "Lehrmeister", "Text");
        _check.Cancel();
        _clock.Advance(ReleasedAdvanceCheck.RetryDelay);

        Assert.False(_check.ShouldRetry(Line4, "Lehrmeister", "Text"));
    }
}

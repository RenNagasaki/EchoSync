using Echosync.Core.Identity;

namespace Echosync.Core.Tests.Identity;

public class LineIdentityResolveTests
{
    private static readonly LocalCharacterName Name = new("Alisa Rhyne");
    private readonly LineIdentity _identity = new();

    private static readonly LineCandidate[] Rows =
    [
        new("quest/000/Test_00001/1", "Welcome, Alisa Rhyne."),
        new("quest/000/Test_00001/2", "The road is long.\nThe night is dark.\nStay close."),
        new("quest/000/Test_00001/3", "Stay close, Alisa."),
        new("quest/000/Test_00001/4", "Welcome"),
    ];

    [Fact]
    public void Resolve_ExactNormalizedMatch_WinsOverContainment() =>
        Assert.Equal("quest/000/Test_00001/4", _identity.ResolveRowKey(["Welcome"], Rows, Name));

    [Fact]
    public void Resolve_ExactMatch_AfterNameAndWhitespaceNormalization() =>
        Assert.Equal("quest/000/Test_00001/1", _identity.ResolveRowKey([" Welcome,\r\n Alisa  Rhyne. "], Rows, Name));

    [Fact]
    public void Resolve_UniqueContainment_ReturnsRowSpreadOverBoxes() =>
        Assert.Equal("quest/000/Test_00001/2", _identity.ResolveRowKey(["The night is dark."], Rows, Name));

    [Fact]
    public void Resolve_AmbiguousContainment_ReturnsNull() =>
        Assert.Null(_identity.ResolveRowKey(["Stay close"], Rows, Name));

    [Fact]
    public void Resolve_AmbiguousExactMatch_ReturnsNull()
    {
        LineCandidate[] rows = [new("custom/a/1", "Hello."), new("custom/a/2", "Hello."), new("custom/a/3", "Hello. Bye.")];
        Assert.Null(_identity.ResolveRowKey(["Hello."], rows, Name));
    }

    [Fact]
    public void Resolve_DuplicateCandidateOfSameRow_CountsAsOneRow()
    {
        LineCandidate[] rows = [new("custom/a/1", "Hello."), new("custom/a/1", "Hello.")];
        Assert.Equal("custom/a/1", _identity.ResolveRowKey(["Hello."], rows, Name));
    }

    [Fact]
    public void Resolve_NoMatch_ReturnsNull() =>
        Assert.Null(_identity.ResolveRowKey(["Something else."], Rows, Name));

    [Fact]
    public void Resolve_NoCandidates_ReturnsNull() =>
        Assert.Null(_identity.ResolveRowKey(["Welcome"], [], Name));

    [Fact]
    public void Resolve_EmptyDisplayedText_ReturnsNull() =>
        Assert.Null(_identity.ResolveRowKey(["  "], Rows, Name));

    [Fact]
    public void Resolve_Choice_JoinsEveryOptionKeyWithNewline()
    {
        LineCandidate[] rows = [new("custom/b/10", "Yes, Alisa will go."), new("custom/b/11", "No.")];
        Assert.Equal("custom/b/10\ncustom/b/11", _identity.ResolveRowKey(["Yes, Alisa will go.", "No."], rows, Name));
    }

    [Fact]
    public void Resolve_ChoiceWithOneUnresolvedOption_ReturnsNull()
    {
        LineCandidate[] rows = [new("custom/b/10", "Yes."), new("custom/b/11", "No.")];
        Assert.Null(_identity.ResolveRowKey(["Yes.", "Maybe."], rows, Name));
    }

    [Fact]
    public void Resolve_NoDisplayedTexts_ReturnsNull() =>
        Assert.Null(_identity.ResolveRowKey([], Rows, Name));
}

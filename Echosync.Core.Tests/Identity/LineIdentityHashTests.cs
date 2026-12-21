using Echosync.Core.Identity;
using Echosync.Data.Protocol;

namespace Echosync.Core.Tests.Identity;

// Expected values from: printf '%s' '<input>' | shasum -a 256, first 16 hex chars uppercase.
public class LineIdentityHashTests
{
    private readonly LineIdentity _identity = new();

    [Fact]
    public void TextHash_Line_HashesTextPrefix() =>
        Assert.Equal("8E85164EF5C77394", _identity.TextHash(LineKind.Line, ["Well met, <pc>!"]));

    [Fact]
    public void TextHash_Choice_JoinsOptionsWithNewline() =>
        Assert.Equal("208CB2FB2F10113B", _identity.TextHash(LineKind.Choice, ["Yes.", "No."]));

    [Fact]
    public void TextHash_HyphenatedLine_EqualsHashOfJoinedWord() =>
        Assert.Equal("9B17E2F04AFF316F",
            _identity.TextHash(LineKind.Line, [_identity.Normalize("Das ver-\rnachlaessigen", new LocalCharacterName("Alisa Rhyne"))]));

    [Fact]
    public void TextHash_Skip_IsEmpty() =>
        Assert.Equal(string.Empty, _identity.TextHash(LineKind.Skip, []));

    [Fact]
    public void TextHash_EmptyLineText_HashesPrefixOnly() =>
        Assert.Equal("1658FAE457C16FC1", _identity.TextHash(LineKind.Line, [""]));

    [Theory]
    [InlineData(0, "D7D6164D8FDE570A")]
    [InlineData(1, "25341D558D0A79E7")]
    public void LineKey_HashesRowKeyAndOccurrence(int occurrence, string expected) =>
        Assert.Equal(expected, _identity.LineKey("quest/000/ClsGla001_00177/12", occurrence));

    [Fact]
    public void LineKey_ChoiceRowKeysJoinedByNewline() =>
        Assert.Equal("4A0E08D8230901A5",
            _identity.LineKey("custom/001/CmnDefRetainerDesk_00001/3\ncustom/001/CmnDefRetainerDesk_00001/4", 0));
}

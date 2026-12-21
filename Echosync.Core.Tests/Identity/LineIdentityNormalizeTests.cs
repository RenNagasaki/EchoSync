using Echosync.Core.Identity;

namespace Echosync.Core.Tests.Identity;

public class LineIdentityNormalizeTests
{
    private static readonly LocalCharacterName Name = new("Alisa Rhyne");
    private readonly LineIdentity _identity = new();

    [Theory]
    [InlineData("Well met, Alisa Rhyne!", "Well met, <pc>!")]
    [InlineData("Ah, Rhyne. And Alisa.", "Ah, <pc>. And <pc>.")]
    [InlineData("Alisa Rhyne, Alisa and Rhyne", "<pc>, <pc> and <pc>")]
    [InlineData("Alisa\nRhyne", "AlisaRhyne")]
    public void Normalize_ReplacesFullThenLastThenFirstName(string text, string expected) =>
        Assert.Equal(expected, _identity.Normalize(text, Name));

    [Theory]
    [InlineData("Alisas book", "Alisas book")]
    [InlineData("Rhyne2 is here", "Rhyne2 is here")]
    [InlineData("MyAlisa", "MyAlisa")]
    [InlineData("(Alisa)", "(<pc>)")]
    [InlineData("Alisa_", "<pc>_")]
    public void Normalize_ReplacesNameOnlyWithoutNeighbouringAsciiLetterOrDigit(string text, string expected) =>
        Assert.Equal(expected, _identity.Normalize(text, Name));

    [Fact]
    public void Normalize_ReplacesLatinNameNextToJapaneseText() =>
        Assert.Equal("<pc>\u3055\u3093\u3001\u3088\u3046\u3053\u305D\u3002<pc>\u69D8", _identity.Normalize("Alisa Rhyne\u3055\u3093\u3001\u3088\u3046\u3053\u305D\u3002Rhyne\u69D8", Name));

    [Fact]
    public void Normalize_DropsNewlinesAndSoftHyphensTrimsAndCollapsesWhitespace() =>
        Assert.Equal("The Adventurers' Guild awaits you.",
            _identity.Normalize("  The Adven\u00ADturers'\r\n Guild \t awaits\u00AD   you.  ", Name));

    [Fact]
    public void Normalize_SingleWordName_ReplacesOnlyTheName() =>
        Assert.Equal("Hello, <pc>. Hello Rhyne.",
            _identity.Normalize("Hello, Alisa. Hello Rhyne.", new LocalCharacterName("Alisa")));

    [Fact]
    public void Normalize_EmptyText_ReturnsEmpty() =>
        Assert.Equal(string.Empty, _identity.Normalize(" \r\n\u00AD ", Name));

    [Fact]
    public void Normalize_DropsHyphenBeforeLoneCarriageReturn() =>
        Assert.Equal("Das vernachlaessigen", _identity.Normalize("Das ver-\rnachlaessigen", Name));

    [Fact]
    public void Normalize_KeepsHyphenBeforeCarriageReturnLineFeed() =>
        Assert.Equal("Ein Bindestrich-wort", _identity.Normalize("Ein Bindestrich-\r\nwort", Name));
}

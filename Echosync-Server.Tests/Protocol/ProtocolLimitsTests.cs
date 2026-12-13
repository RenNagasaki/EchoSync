using Echosync.Data.Protocol;

namespace Echosync.Server.Tests.Protocol;

public class ProtocolLimitsTests
{
    [Theory]
    [InlineData("a", true)]
    [InlineData("My-Group_01", true)]
    [InlineData("abcdefghijklmnopqrstuvwxyz012345", true)]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("with space", false)]
    [InlineData("slash/path", false)]
    [InlineData("dot.name", false)]
    [InlineData("umlaut\u00e4", false)]
    [InlineData("trailing\n", false)]
    public void IsValidChannel_FollowsPatternAndLength(string? channel, bool expected)
    {
        Assert.Equal(expected, ProtocolLimits.IsValidChannel(channel));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void IsValidPassword_AcceptsOneTo64Characters(int length, bool expected)
    {
        Assert.Equal(expected, ProtocolLimits.IsValidPassword(new string('p', length)));
    }

    [Fact]
    public void IsValidPassword_RejectsNull()
    {
        Assert.False(ProtocolLimits.IsValidPassword(null));
    }

    [Fact]
    public void IsValidPassword_CountsSurrogatePairAsOneCharacter()
    {
        var password = string.Concat(Enumerable.Repeat("\U0001F600", 64));
        Assert.Equal(128, password.Length);

        Assert.True(ProtocolLimits.IsValidPassword(password));
    }

    [Theory]
    [InlineData(64, true)]
    [InlineData(65, false)]
    public void IsValidKey_AllowsAtMost64Characters(int length, bool expected)
    {
        Assert.Equal(expected, ProtocolLimits.IsValidKey(new string('k', length)));
    }

    [Fact]
    public void IsValidKey_AcceptsEmpty()
    {
        Assert.True(ProtocolLimits.IsValidKey(""));
    }

    [Theory]
    [InlineData("Alice", "Alice")]
    [InlineData("  Alice  ", "Alice")]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    [InlineData("Al\u0007ice\n", "Alice")]
    [InlineData("\tBob\r\n", "Bob")]
    [InlineData("A\u0000B\u001FC\u007FD\u0085E", "ABCDE")]
    public void NormalizeDisplayName_TrimsAndRemovesControlCharacters(string? input, string expected)
    {
        Assert.Equal(expected, ProtocolLimits.NormalizeDisplayName(input));
    }

    [Theory]
    [InlineData("\u202EecilA", "ecilA")]
    [InlineData("Al\u200Bice", "Alice")]
    [InlineData("\uFEFFBob\u200D\u2066", "Bob")]
    [InlineData("\u200E \u200FAlice", "Alice")]
    public void NormalizeDisplayName_RemovesInvisibleFormatCharacters(string input, string expected)
    {
        Assert.Equal(expected, ProtocolLimits.NormalizeDisplayName(input));
    }

    [Fact]
    public void NormalizeDisplayName_Keeps24Characters()
    {
        var name = "abcdefghijklmnopqrstuvwx";

        Assert.Equal(name, ProtocolLimits.NormalizeDisplayName(name));
    }

    [Fact]
    public void NormalizeDisplayName_Cuts25CharactersTo24()
    {
        Assert.Equal("abcdefghijklmnopqrstuvwx", ProtocolLimits.NormalizeDisplayName("abcdefghijklmnopqrstuvwxy"));
    }

    [Fact]
    public void NormalizeDisplayName_CountsAfterRemovingControlAndTrimming()
    {
        var input = "   \u0001" + new string('n', 24) + "\u0002   ";

        Assert.Equal(new string('n', 24), ProtocolLimits.NormalizeDisplayName(input));
    }

    [Fact]
    public void NormalizeDisplayName_DoesNotLeaveTrailingSpaceAfterCut()
    {
        var input = new string('a', 23) + " bcd";

        Assert.Equal(new string('a', 23), ProtocolLimits.NormalizeDisplayName(input));
    }

    [Fact]
    public void NormalizeDisplayName_NeverSplitsASurrogatePair()
    {
        var input = string.Concat(Enumerable.Repeat("\U0001F600", 25));

        var result = ProtocolLimits.NormalizeDisplayName(input);

        Assert.Equal(string.Concat(Enumerable.Repeat("\U0001F600", 24)), result);
    }
}

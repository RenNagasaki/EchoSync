using Echosync.Server.Sync;

namespace Echosync.Server.Tests.Sync;

public class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher hasher = new(iterations: 10);

    [Fact]
    public void Hash_UsesARandomSalt_AndBothHashesVerify()
    {
        var first = hasher.Hash("secret");
        var second = hasher.Hash("secret");

        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.Hash, second.Hash);
        Assert.Equal((16, 32, 10), (first.Salt.Length, first.Hash.Length, first.Iterations));
        Assert.True(hasher.Verify("secret", first));
        Assert.True(hasher.Verify("secret", second));
    }

    [Theory]
    [InlineData("Secret")]
    [InlineData("secret ")]
    [InlineData("")]
    public void Verify_RejectsAnyOtherPassword(string candidate)
    {
        var stored = hasher.Hash("secret");

        Assert.False(hasher.Verify(candidate, stored));
    }

    [Fact]
    public void Verify_UsesTheStoredIterationCount()
    {
        var stored = new Pbkdf2PasswordHasher(iterations: 3).Hash("secret");

        Assert.True(hasher.Verify("secret", stored));
    }
}

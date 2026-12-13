namespace Echosync.Server.Sync;

public sealed record PasswordHash(byte[] Salt, byte[] Hash, int Iterations);

public interface IPasswordHasher
{
    PasswordHash Hash(string password);

    bool Verify(string password, PasswordHash stored);
}

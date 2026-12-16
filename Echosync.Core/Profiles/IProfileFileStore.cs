namespace Echosync.Core.Profiles;

public interface IProfileFileStore
{
    // Null when the character has no readable profile.
    ConnectionProfile? Read(ulong contentId);

    void Write(ulong contentId, ConnectionProfile profile);
}

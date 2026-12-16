namespace Echosync.Core.Profiles;

// The settings all characters share; Template seeds the profile of a character seen for the first time.
public interface ISharedSettings
{
    bool Enabled { get; }

    ConnectionProfile Template { get; }
}

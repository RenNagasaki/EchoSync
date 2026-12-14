using Echosync.Core.Sync;

namespace Echosync.Game;

public interface ILocationReader
{
    // Null without a local player (login screen, logout, zoning).
    LocationSnapshot? Read();
}

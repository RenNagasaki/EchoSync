using Dalamud.Plugin.Services;
using Echosync.Core.Sync;

namespace Echosync.Game;

public sealed class LocationReader : ILocationReader
{
    private readonly IObjectTable _objectTable;
    private readonly IClientState _clientState;

    public LocationReader(IObjectTable objectTable, IClientState clientState)
    {
        _objectTable = objectTable;
        _clientState = clientState;
    }

    public LocationSnapshot? Read()
    {
        var player = _objectTable.LocalPlayer;
        if (player == null)
            return null;

        var position = player.Position;
        return new LocationSnapshot(
            player.CurrentWorld.RowId,
            _clientState.TerritoryType,
            _clientState.Instance,
            position.X,
            position.Y,
            position.Z);
    }
}

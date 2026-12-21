using System;
using Dalamud.Plugin;
using EchoData.Sharing;

namespace Echosync.Game;

public sealed class DalamudDataShare : IDataShare
{
    private readonly IDalamudPluginInterface _pluginInterface;

    public DalamudDataShare(IDalamudPluginInterface pluginInterface)
    {
        _pluginInterface = pluginInterface;
    }

    public T GetOrCreate<T>(string tag, Func<T> factory) where T : class => _pluginInterface.GetOrCreateData(tag, factory);

    public void Relinquish(string tag) => _pluginInterface.RelinquishData(tag);
}

using System;

namespace Echosync.Game;

public interface ITalkAdapter : IDisposable
{
    // Called once per framework update, after the session tracker and before the client pump.
    void Update();
}

using System;

namespace Echosync.Game;

public interface ISkipPromptAdapter : IDisposable
{
    // Called once per framework update, after the session tracker and before the client pump.
    void Update();

    // True only for the SelectYesno instance this adapter took as the cutscene skip prompt.
    bool IsSkipPrompt(nint addonAddress);
}

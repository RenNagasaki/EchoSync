using Echosync.Data.Protocol;

namespace Echosync.Server.Sync;

public static class SyncConstants
{
    public const float ProximityRangeYalms = 10f;
    public static readonly TimeSpan StartHoldWindow = TimeSpan.FromSeconds(5);
    public static readonly TimeSpan LocationStaleness = TimeSpan.FromSeconds(5);
    public const CutsceneSkipMode DefaultCutsceneSkip = CutsceneSkipMode.Free;
}

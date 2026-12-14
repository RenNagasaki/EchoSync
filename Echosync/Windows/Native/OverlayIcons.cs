using Echosync.Core.Presentation;

namespace Echosync.Windows.Native;

// Candidate game icon ids, unverified: they were picked without game access and are checked in M4.
public static class OverlayIcons
{
    public const uint Ready = 60081;
    public const uint Waiting = 60082;
    public const uint Disconnected = 61502;

    public static uint For(OverlayMemberState state) => state switch
    {
        OverlayMemberState.Ready => Ready,
        OverlayMemberState.Disconnected => Disconnected,
        _ => Waiting,
    };
}

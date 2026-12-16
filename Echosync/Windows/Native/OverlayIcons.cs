using Echosync.Core.Presentation;

namespace Echosync.Windows.Native;

// Checked against the game data in M4: 60081 blue check mark, 60072 grey question mark, 61502 red cross.
public static class OverlayIcons
{
    public const uint Ready = 60081;
    public const uint Waiting = 60072;
    public const uint Disconnected = 61502;

    public static uint For(OverlayMemberState state) => state switch
    {
        OverlayMemberState.Ready => Ready,
        OverlayMemberState.Disconnected => Disconnected,
        _ => Waiting,
    };

    // Share of the icon the glyph covers (measured in the game textures), so all three glyphs render equally large.
    public static float SizeFor(OverlayMemberState state, float glyphSize) => glyphSize / (state switch
    {
        OverlayMemberState.Ready => 31f / 32f,
        OverlayMemberState.Disconnected => 22f / 32f,
        _ => 18f / 28f,
    });
}

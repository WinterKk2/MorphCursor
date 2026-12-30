using MorphCursor.Core;

namespace MorphCursor.App.Rendering;

// Reserve space once per setting/DPI change. Key presses never resize a
// window, allocate a new cursor bitmap or move its hotspot.
internal static class KeyboardLayout
{
    internal static double Radius(CursorSettings s) => !s.KeyPulseEnabled ? 0 :
        s.KeyEffect == KeyboardEffect.Keycap ? Math.Ceiling(102 * s.KeycapSize) + 2 :
        Math.Ceiling(KeyBurst.MaxRadius + 21 * s.KeyGlyphSize);

    // Cursor shapes have different optical centres and click hotspots.
    internal static (double X, double Y) Center(CursorSettings s, CursorState state) => state switch
    {
        CursorState.Arrow or CursorState.Unknown or CursorState.UpArrow => s.BaseStyle switch
        {
            CursorBaseStyle.Chevron => (7.4, 8.8),
            CursorBaseStyle.Dot => (0, 0),
            CursorBaseStyle.WindowsArrow => (6.8, 10.5),
            _ => (6.7, 10.4)
        },
        CursorState.Help or CursorState.AppStarting => (10, 9),
        CursorState.Link when s.LinkStyle == LinkCursorStyle.Hand => (4, 11),
        _ => (0, 0)
    };

    internal static double ShellSide(CursorSettings s) =>
        s.KeyEffect == KeyboardEffect.Keycap ? 248 * s.KeycapSize : Radius(s) / .375;
}

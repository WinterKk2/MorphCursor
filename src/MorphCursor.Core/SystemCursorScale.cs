namespace MorphCursor.Core;

public static class SystemCursorScale
{
    // If Windows requests an enlarged accessibility cursor, supply enough
    // transparent pixels without enlarging the artwork or moving the tip.
    public static int MinimumNativeSide(int baseSize, uint dpi) =>
        baseSize is > 32 and <= 256
            ? Math.Min(256, (int)Math.Round(baseSize * Math.Clamp(dpi, 96, 480) / 96d))
            : 0;

    public static int ResolveCanvasSize(
        double cursorSize,
        uint systemDpi)
    {
        var size = Math.Clamp(
            (int)Math.Round(
                32
                * Math.Clamp(cursorSize, 0.5, 3)
                * Math.Clamp(systemDpi, 96, 480)
                / 96d),
            16,
            480);
        return size % 2 == 0 ? size : size + 1;
    }
}

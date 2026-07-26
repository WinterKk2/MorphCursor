namespace MorphCursor.Core;

public static class SystemCursorScale
{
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

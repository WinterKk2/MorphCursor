namespace MorphCursor.Core;

public static class CursorVisibilityPolicy
{
    public static bool ShouldRenderOverlay(
        CursorState state,
        bool shellFallbackEnabled,
        bool pointerOverProtectedShell) =>
        state != CursorState.Unknown &&
        !(shellFallbackEnabled && pointerOverProtectedShell);
}

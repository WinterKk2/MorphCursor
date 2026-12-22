namespace MorphCursor.Core;

public static class CursorVisibilityPolicy
{
    public static bool ShouldRenderOverlay(
        CursorState state,
        bool shellFallbackEnabled,
        bool pointerOverProtectedShell,
        bool pointerOverElevatedWindow = false,
        bool fullscreenYieldActive = false) =>
        state != CursorState.Unknown &&
        !fullscreenYieldActive &&
        !pointerOverElevatedWindow &&
        !(shellFallbackEnabled && pointerOverProtectedShell);
}

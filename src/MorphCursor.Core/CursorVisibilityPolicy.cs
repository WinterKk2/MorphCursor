namespace MorphCursor.Core;

public static class CursorVisibilityPolicy
{
    public static bool ShouldUseStaticTheme(
        CursorSettings settings,
        bool animationEnabled,
        bool secureDesktop,
        bool protectedShell,
        bool elevatedWindow,
        bool fullscreen) =>
        settings.HideNativeCursor &&
        (!animationEnabled || secureDesktop || elevatedWindow ||
         (settings.ShellCursorFallback && protectedShell) ||
         (settings.PauseInFullscreen && fullscreen));

    // Native frames are for interactive Shell surfaces only. Never animate
    // the system cursor during a pause, secure desktop or fullscreen yield.
    public static bool ShouldAnimateShell(
        CursorSettings settings, bool animationEnabled, bool secureDesktop,
        bool protectedShell, bool elevatedWindow, bool fullscreen) =>
        settings.HideNativeCursor && settings.ShellCursorFallback &&
        settings.ShellCursorAnimation && protectedShell && animationEnabled &&
        !secureDesktop && !elevatedWindow && !(settings.PauseInFullscreen && fullscreen);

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

namespace MorphCursor.Core;

public static class CursorVisibilityPolicy
{
    public static bool ShouldUseStaticTheme(
        CursorSettings settings,
        bool animationEnabled,
        bool secureDesktop,
        bool protectedShell,
        bool elevatedWindow,
        bool fullscreen,
        bool staticOnly = false) =>
        settings.HideNativeCursor &&
        (!animationEnabled || secureDesktop || elevatedWindow || staticOnly ||
         (settings.ShellCursorFallback && protectedShell) ||
         (settings.PauseInFullscreen && fullscreen));

    // Standard cursor images work across integrity levels without an overlay.
    // A static-only hit (e.g. a match or consent prompt) takes precedence.
    public static bool ShouldAnimateShell(
        CursorSettings settings, bool animationEnabled, bool secureDesktop,
        bool protectedShell, bool elevatedWindow, bool fullscreen, bool staticOnly = false) =>
        settings.HideNativeCursor && settings.ShellCursorFallback &&
        settings.ShellCursorAnimation && (protectedShell || elevatedWindow) && animationEnabled &&
        !secureDesktop && !staticOnly && !(settings.PauseInFullscreen && fullscreen);

    // The launcher, Chromium lobby and in-game client are separate windows.
    // Keep windowed matches covered even if process metadata is unavailable.
    public static bool IsMatchWindow(string? processName, string windowClass) =>
        string.Equals(processName, "League of Legends", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(windowClass, "RiotWindowClass", StringComparison.OrdinalIgnoreCase);

    public static bool ShouldRenderOverlay(
        CursorState state,
        bool shellFallbackEnabled,
        bool pointerOverProtectedShell,
        bool pointerOverElevatedWindow = false,
        bool fullscreenYieldActive = false,
        bool staticOnly = false) =>
        state != CursorState.Unknown &&
        !staticOnly &&
        !fullscreenYieldActive &&
        !pointerOverElevatedWindow &&
        !(shellFallbackEnabled && pointerOverProtectedShell);
}

using System.Text;
using MorphCursor.App.Interop;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

/// <summary>
/// 检测前台是否存在全屏独占或无边框全屏应用，使动态覆盖层自动避让而不破坏游戏或视频全屏体验。
/// </summary>
internal static class FullscreenDetector
{
    private static readonly HashSet<string> DesktopAndShellClasses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd"
        };

    internal static bool IsFullscreenForegroundActive(
        nint ownOverlayWindow,
        nint ownSettingsWindow)
    {
        var foreground = NativeMethods.GetForegroundWindow();
        var kind = ProtectedShellDetector.ClassifyForeground(foreground);
        if (kind == ProtectedShellDetector.ForegroundKind.SystemOverlay) return false;
        if (kind == ProtectedShellDetector.ForegroundKind.Match) return true;
        return IsFullscreen(foreground, ownOverlayWindow, ownSettingsWindow);
    }

    internal static bool IsFullscreen(nint foreground, nint ownOverlayWindow, nint ownSettingsWindow)
    {
        if (NativeMethods.SHQueryUserNotificationState(out var notificationState) == 0 &&
            notificationState == NativeMethods.QunsRunningD3dFullScreen)
        {
            return true;
        }

        if (foreground == nint.Zero ||
            foreground == ownOverlayWindow ||
            foreground == ownSettingsWindow ||
            !NativeMethods.IsWindowVisible(foreground) ||
            IsWindowCloaked(foreground))
        {
            return false;
        }

        var className = new StringBuilder(128);
        NativeMethods.GetClassName(foreground, className, className.Capacity);
        if (DesktopAndShellClasses.Contains(className.ToString()))
        {
            return false;
        }

        var style = NativeMethods.GetWindowLongPtr(
            foreground,
            NativeMethods.GwlStyle).ToInt64();
        if ((style & NativeMethods.WsMaximize.ToInt64()) != 0 ||
            (style & NativeMethods.WsThickFrame.ToInt64()) != 0 ||
            (style & NativeMethods.WsCaption.ToInt64()) == NativeMethods.WsCaption.ToInt64())
        {
            return false;
        }

        return NativeMethods.CoversMonitor(foreground);
    }

    internal static bool IsExcluded(CursorExclusions apps, nint foreground, nint overlay, int x, int y)
    {
        if (!apps.Enabled || foreground == 0) return false;
        if (apps.Matches(ProtectedShellDetector.ProcessNameOf(foreground))) return true;
        // Upscalers can be click-through while the source player retains focus.
        // Only consider visible fullscreen surfaces above it on this monitor.
        var window = foreground;
        for (var depth = 0; depth < 48; depth++)
        {
            window = NativeMethods.GetWindow(window, NativeMethods.GwHwndPrev);
            if (window == 0 || window == foreground) break;
            if (window == overlay || !NativeMethods.IsWindowVisible(window) ||
                !NativeMethods.GetWindowRect(window, out var rect) ||
                x < rect.Left || x >= rect.Right || y < rect.Top || y >= rect.Bottom) continue;
            if (NativeMethods.CoversMonitor(window) && !IsWindowCloaked(window) &&
                apps.Matches(ProtectedShellDetector.ProcessNameOf(window))) return true;
        }
        return false;
    }

    private static bool IsWindowCloaked(nint window)
    {
        var result = NativeMethods.DwmGetWindowAttribute(
            window,
            NativeMethods.DwmwaCloaked,
            out var cloaked,
            sizeof(int));
        return result == 0 && cloaked != 0;
    }
}

using System.Runtime.InteropServices;
using System.Text;
using MorphCursor.App.Interop;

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
        if (NativeMethods.SHQueryUserNotificationState(out var notificationState) == 0 &&
            notificationState == NativeMethods.QunsRunningD3dFullScreen)
        {
            return true;
        }

        var foreground = NativeMethods.GetForegroundWindow();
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

        if (!NativeMethods.GetWindowRect(foreground, out var windowRect))
        {
            return false;
        }

        var monitor = NativeMethods.MonitorFromWindow(
            foreground,
            NativeMethods.MonitorDefaultToNearest);
        if (monitor == nint.Zero)
        {
            return false;
        }

        var monitorInfo = new NativeMethods.MonitorInfo
        {
            Size = Marshal.SizeOf<NativeMethods.MonitorInfo>()
        };
        if (!NativeMethods.GetMonitorInfo(monitor, ref monitorInfo))
        {
            return false;
        }

        var bounds = monitorInfo.MonitorBounds;
        return Math.Abs(windowRect.Left - bounds.Left) <= 1 &&
               Math.Abs(windowRect.Top - bounds.Top) <= 1 &&
               Math.Abs(windowRect.Right - bounds.Right) <= 1 &&
               Math.Abs(windowRect.Bottom - bounds.Bottom) <= 1;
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

using System.Diagnostics;
using MorphCursor.App.Interop;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

internal static class ProtectedShellDetector
{
    private static readonly HashSet<string> StartMenuProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "StartMenuExperienceHost"
        };
    private static nint _lastWindow;
    private static bool _lastResult;
    private static uint _lastDpi = 96;

    internal static ProtectedShellHit Detect(
        int screenX,
        int screenY,
        nint excludedWindow)
    {
        var point = new NativeMethods.Point
        {
            X = screenX,
            Y = screenY
        };
        var window = ResolveWindowAtPoint(point, excludedWindow);
        if (window == nint.Zero)
        {
            return new ProtectedShellHit(
                false,
                NativeMethods.GetDpiForSystem());
        }
        if (window == _lastWindow)
        {
            return new ProtectedShellHit(_lastResult, _lastDpi);
        }

        var rootWindow = NativeMethods.GetAncestor(
            window,
            NativeMethods.GaRoot);
        if (rootWindow == nint.Zero)
        {
            rootWindow = window;
        }
        var dpi = NativeMethods.GetDpiForWindow(rootWindow);
        if (dpi == 0)
        {
            dpi = NativeMethods.GetDpiForSystem();
        }

        var className = new System.Text.StringBuilder(128);
        NativeMethods.GetClassName(
            window,
            className,
            className.Capacity);
        var rootClassName = new System.Text.StringBuilder(128);
        NativeMethods.GetClassName(
            rootWindow,
            rootClassName,
            rootClassName.Capacity);

        NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
        {
            _lastWindow = window;
            _lastResult = false;
            _lastDpi = dpi;
            return new ProtectedShellHit(false, dpi);
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            var startMenuVisible =
                IsExplorerPopupMenu(
                    process.ProcessName,
                    className.ToString(),
                    rootClassName.ToString())
                && IsStartMenuVisible();
            var isProtectedSurface =
                ProtectedShellClassifier.IsProtectedSurface(
                    process.ProcessName,
                    className.ToString(),
                    rootClassName.ToString(),
                    startMenuVisible);
            _lastWindow = window;
            _lastResult =
                isProtectedSurface ||
                StartMenuProcessNames.Contains(process.ProcessName);
            _lastDpi = dpi;
            return new ProtectedShellHit(_lastResult, dpi);
        }
        catch (ArgumentException)
        {
            _lastWindow = window;
            _lastResult = false;
            _lastDpi = dpi;
            return new ProtectedShellHit(false, dpi);
        }
        catch (InvalidOperationException)
        {
            _lastWindow = window;
            _lastResult = false;
            _lastDpi = dpi;
            return new ProtectedShellHit(false, dpi);
        }
    }

    private static nint ResolveWindowAtPoint(
        NativeMethods.Point point,
        nint excludedWindow)
    {
        var window = NativeMethods.WindowFromPoint(point);
        if (excludedWindow == nint.Zero ||
            !BelongsToWindow(window, excludedWindow))
        {
            return window;
        }

        var candidate = NativeMethods.GetWindow(
            excludedWindow,
            NativeMethods.GwHwndNext);
        while (candidate != nint.Zero)
        {
            if (NativeMethods.IsWindowVisible(candidate) &&
                NativeMethods.GetWindowRect(
                    candidate,
                    out var rectangle) &&
                Contains(rectangle, point) &&
                !HasTransparentExtendedStyle(candidate))
            {
                return candidate;
            }

            candidate = NativeMethods.GetWindow(
                candidate,
                NativeMethods.GwHwndNext);
        }

        return nint.Zero;
    }

    private static bool BelongsToWindow(
        nint window,
        nint candidateRoot)
    {
        if (window == nint.Zero)
        {
            return false;
        }

        return window == candidateRoot ||
               NativeMethods.GetAncestor(
                   window,
                   NativeMethods.GaRoot) == candidateRoot;
    }

    private static bool Contains(
        NativeMethods.Rect rectangle,
        NativeMethods.Point point) =>
        point.X >= rectangle.Left &&
        point.X < rectangle.Right &&
        point.Y >= rectangle.Top &&
        point.Y < rectangle.Bottom;

    private static bool HasTransparentExtendedStyle(nint window) =>
        (NativeMethods.GetWindowLongPtr(
            window,
            NativeMethods.GwlExStyle).ToInt64() &
         NativeMethods.WsExTransparent.ToInt64()) != 0;

    private static bool IsExplorerPopupMenu(
        string processName,
        string windowClass,
        string rootWindowClass) =>
        processName.Equals(
            "explorer",
            StringComparison.OrdinalIgnoreCase)
        && (windowClass.Equals(
                "#32768",
                StringComparison.OrdinalIgnoreCase)
            || rootWindowClass.Equals(
                "#32768",
                StringComparison.OrdinalIgnoreCase));

    private static bool IsStartMenuVisible()
    {
        var isVisible = false;
        NativeMethods.EnumWindows(
            (window, _) =>
            {
                if (!NativeMethods.IsWindowVisible(window) ||
                    IsWindowCloaked(window))
                {
                    return true;
                }

                NativeMethods.GetWindowThreadProcessId(
                    window,
                    out var processId);
                if (processId == 0)
                {
                    return true;
                }

                try
                {
                    using var process =
                        Process.GetProcessById((int)processId);
                    if (!StartMenuProcessNames.Contains(
                            process.ProcessName))
                    {
                        return true;
                    }

                    isVisible = true;
                    return false;
                }
                catch (ArgumentException)
                {
                    return true;
                }
                catch (InvalidOperationException)
                {
                    return true;
                }
            },
            nint.Zero);
        return isVisible;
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

    internal readonly record struct ProtectedShellHit(
        bool IsProtected,
        uint Dpi);
}

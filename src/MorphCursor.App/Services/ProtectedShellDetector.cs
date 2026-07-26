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

    internal static ProtectedShellHit Detect(int screenX, int screenY)
    {
        var window = NativeMethods.WindowFromPoint(new NativeMethods.Point
        {
            X = screenX,
            Y = screenY
        });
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
            var isProtectedSurface =
                ProtectedShellClassifier.IsProtectedSurface(
                    process.ProcessName,
                    className.ToString(),
                    rootClassName.ToString());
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

    internal readonly record struct ProtectedShellHit(
        bool IsProtected,
        uint Dpi);
}

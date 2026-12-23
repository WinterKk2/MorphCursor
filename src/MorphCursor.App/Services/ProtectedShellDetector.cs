using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using MorphCursor.App.Interop;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

/// <summary>
/// 轻量检测指针下方是否为受保护的 Windows Shell 表面或更高权限窗口（UIPI），避免枚举 Process 对象产生句柄与内存抖动。
/// </summary>
internal static class ProtectedShellDetector
{
    private const int ProcessCacheLimit = 256;
    // The same popup HWND may outlive the opening or closing animation of Start.
    private const int PopupRefreshMilliseconds = 80;
    private static long _refreshAfter = long.MaxValue;

    private static readonly uint CurrentIntegrityRid = QueryCurrentProcessIntegrityRid();
    private static readonly Dictionary<uint, ProcessMetadata> ProcessCache = [];
    private static readonly object CacheSync = new();

    private static nint _startWindow;
    private static nint _lastWindow;
    private static bool _lastProtectedShell;
    private static bool _lastElevatedWindow;
    private static uint _lastDpi = 96;
    private static nint _lastForeground;
    private static bool _taskSwitcherForeground;

    internal static bool IsTaskSwitcherForeground()
    {
        var foreground = NativeMethods.GetForegroundWindow();
        if (foreground == _lastForeground)
            return _taskSwitcherForeground;

        _lastForeground = foreground;
        _taskSwitcherForeground = false;
        if (foreground != nint.Zero)
        {
            var name = new StringBuilder(128);
            NativeMethods.GetClassName(foreground, name, name.Capacity);
            _taskSwitcherForeground = name.ToString() is "MultitaskingViewFrame" or "TaskSwitcherWnd";
        }
        return _taskSwitcherForeground;
    }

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
            _lastWindow = nint.Zero;
            return new ProtectedShellHit(
                false,
                false,
                NativeMethods.GetDpiForSystem());
        }

        var now = Environment.TickCount64;
        if (window == _lastWindow && now < _refreshAfter)
        {
            return new ProtectedShellHit(
                _lastProtectedShell,
                _lastElevatedWindow,
                _lastDpi);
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

        var className = new StringBuilder(128);
        NativeMethods.GetClassName(window, className, className.Capacity);
        var rootClassName = new StringBuilder(128);
        NativeMethods.GetClassName(
            rootWindow,
            rootClassName,
            rootClassName.Capacity);

        NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
        {
            // The shell can briefly lose its target during an animated transition.
            _lastWindow = nint.Zero;
            _lastProtectedShell = false;
            _lastElevatedWindow = false;
            _lastDpi = dpi;
            return new ProtectedShellHit(false, false, dpi);
        }

        var metadata = GetProcessMetadata(processId);
        string? rootProcessName = null;
        if (rootWindow != window)
        {
            NativeMethods.GetWindowThreadProcessId(rootWindow, out var rootProcessId);
            if (rootProcessId != 0 && rootProcessId != processId)
            {
                rootProcessName = GetProcessMetadata(rootProcessId).ProcessName;
            }
        }

        var windowClassText = className.ToString();
        var rootClassText = rootClassName.ToString();

        var isExplorerPopup = ProtectedShellClassifier.IsExplorerPopup(
            metadata.ProcessName, windowClassText, rootClassText, rootProcessName);
        _refreshAfter = isExplorerPopup ? now + PopupRefreshMilliseconds : long.MaxValue;
        var popupOutsideDesktop = false;
        var startMenuVisible = isExplorerPopup &&
            IsStartMenuVisible(rootWindow, point, out popupOutsideDesktop);
        var isProtectedSurface =
            ProtectedShellClassifier.IsProtectedSurface(
                metadata.ProcessName,
                windowClassText,
                rootClassText,
                startMenuVisible,
                rootProcessName,
                popupOutsideDesktop);

        _lastWindow = window;
        _lastProtectedShell = isProtectedSurface;
        _lastElevatedWindow = metadata.IsHigherIntegrity;
        _lastDpi = dpi;
        return new ProtectedShellHit(
            isProtectedSurface,
            metadata.IsHigherIntegrity,
            dpi);
    }

    private static ProcessMetadata GetProcessMetadata(uint processId)
    {
        lock (CacheSync)
        {
            if (ProcessCache.TryGetValue(processId, out var cached))
            {
                return cached;
            }
        }

        var metadata = QueryProcessMetadata(processId);
        lock (CacheSync)
        {
            if (ProcessCache.Count >= ProcessCacheLimit)
            {
                ProcessCache.Clear();
            }

            ProcessCache[processId] = metadata;
        }

        return metadata;
    }

    private static ProcessMetadata QueryProcessMetadata(uint processId)
    {
        var handle = NativeMethods.OpenProcess(
            NativeMethods.ProcessQueryLimitedInformation,
            inheritHandle: false,
            processId);
        if (handle == nint.Zero)
        {
            var accessDenied = Marshal.GetLastWin32Error() == 5;
            return new ProcessMetadata(
                string.Empty,
                IsHigherIntegrity: accessDenied && CurrentIntegrityRid < 0x3000u);
        }

        try
        {
            var processName = string.Empty;
            var pathBuffer = new StringBuilder(260);
            var size = pathBuffer.Capacity;
            if (NativeMethods.QueryFullProcessImageName(
                    handle,
                    0,
                    pathBuffer,
                    ref size) && size > 0)
            {
                processName = Path.GetFileNameWithoutExtension(
                    pathBuffer.ToString(0, size));
            }

            var integrityRid = QueryProcessIntegrityRid(handle, out var tokenError);
            var isHigher = integrityRid > 0
                ? integrityRid > CurrentIntegrityRid
                : tokenError == 5 && CurrentIntegrityRid < 0x3000u;
            return new ProcessMetadata(processName, isHigher);
        }
        finally
        {
            NativeMethods.CloseHandle(handle);
        }
    }

    private static uint QueryCurrentProcessIntegrityRid()
    {
        using var current = System.Diagnostics.Process.GetCurrentProcess();
        var rid = QueryProcessIntegrityRid(current.Handle, out _);
        return rid == 0 ? 0x2000u : rid;
    }

    private static uint QueryProcessIntegrityRid(
        nint processHandle,
        out int lastError)
    {
        if (!NativeMethods.OpenProcessToken(
                processHandle,
                NativeMethods.TokenQuery,
                out var tokenHandle))
        {
            lastError = Marshal.GetLastWin32Error();
            return 0;
        }

        lastError = 0;

        try
        {
            NativeMethods.GetTokenInformation(
                tokenHandle,
                NativeMethods.TokenIntegrityLevel,
                nint.Zero,
                0,
                out var requiredLength);
            if (requiredLength <= 0)
            {
                return 0;
            }

            var buffer = Marshal.AllocHGlobal(requiredLength);
            try
            {
                if (!NativeMethods.GetTokenInformation(
                        tokenHandle,
                        NativeMethods.TokenIntegrityLevel,
                        buffer,
                        requiredLength,
                        out _))
                {
                    return 0;
                }

                var label = Marshal.PtrToStructure<NativeMethods.TokenMandatoryLabel>(buffer);
                if (label.Label.Sid == nint.Zero)
                {
                    return 0;
                }

                var countPointer = NativeMethods.GetSidSubAuthorityCount(label.Label.Sid);
                if (countPointer == nint.Zero)
                {
                    return 0;
                }

                var subAuthorityCount = Marshal.ReadByte(countPointer);
                if (subAuthorityCount == 0)
                {
                    return 0;
                }

                var ridPointer = NativeMethods.GetSidSubAuthority(
                    label.Label.Sid,
                    (uint)(subAuthorityCount - 1));
                return ridPointer == nint.Zero
                    ? 0
                    : (uint)Marshal.ReadInt32(ridPointer);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            NativeMethods.CloseHandle(tokenHandle);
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

    private static bool IsStartMenuVisible(
        nint popupRoot,
        NativeMethods.Point point,
        out bool popupOutsideDesktop)
    {
        popupOutsideDesktop = false;
        if (_startWindow != nint.Zero && IsVisibleStartWindow(_startWindow))
        {
            return true;
        }

        _startWindow = nint.Zero;
        // Over Start, WindowFromPoint can hit an Explorer XAML menu even
        // though neither menu appears in the desktop stack at this point.
        // An ordinary Win+X popup *is* present there. Match the actual HWND.
        var popupOnDesktop = false;
        var window = NativeMethods.GetTopWindow(nint.Zero);
        for (var i = 0; window != nint.Zero && i < 64; i++)
        {
            if (window == popupRoot && IsVisibleAtPoint(window, point))
            {
                popupOnDesktop = true;
            }

            if (IsVisibleStartWindow(window))
            {
                _startWindow = window;
                return true;
            }

            window = NativeMethods.GetWindow(window, NativeMethods.GwHwndNext);
        }

        // Preserve the desktop-window path when the front part of the list
        // is crowded or a menu was reordered during the walk.
        if (window != nint.Zero)
        {
            NativeMethods.EnumWindows((candidate, _) =>
            {
                if (candidate == popupRoot && IsVisibleAtPoint(candidate, point))
                {
                    popupOnDesktop = true;
                }

                if (!IsVisibleStartWindow(candidate))
                {
                    return true;
                }

                _startWindow = candidate;
                return false;
            }, nint.Zero);
        }

        popupOutsideDesktop = !popupOnDesktop;
        return _startWindow != nint.Zero;
    }

    private static bool IsVisibleAtPoint(nint window, NativeMethods.Point point) =>
        NativeMethods.IsWindowVisible(window) &&
        !IsWindowCloaked(window) &&
        NativeMethods.GetWindowRect(window, out var bounds) &&
        Contains(bounds, point);

    private static bool IsVisibleStartWindow(nint window)
    {
        if (!NativeMethods.IsWindowVisible(window))
        {
            return false;
        }

        NativeMethods.GetWindowThreadProcessId(window, out var processId);
        return processId != 0 &&
               ProtectedShellClassifier.IsStartHost(GetProcessMetadata(processId).ProcessName) &&
               !IsWindowCloaked(window) &&
               NativeMethods.GetWindowRect(window, out var bounds) &&
               bounds.Right > bounds.Left && bounds.Bottom > bounds.Top;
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

    private readonly record struct ProcessMetadata(
        string ProcessName,
        bool IsHigherIntegrity);

    internal readonly record struct ProtectedShellHit(
        bool IsProtected,
        bool IsElevated,
        uint Dpi);
}

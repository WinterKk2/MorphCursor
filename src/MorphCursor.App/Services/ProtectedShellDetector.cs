using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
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
    private static long _lastHitAt;

    private static readonly uint CurrentIntegrityRid = QueryCurrentProcessIntegrityRid();
    private static readonly Dictionary<uint, (ProcessMetadata Value, long Expires)> ProcessCache = [];
    private static readonly object CacheSync = new();

    internal static nint PointerHostWindow { get; set; }
    private static nint _startWindow;
    private static uint _taskbarProcessId;
    private static nint _lastWindow;
    private static ProtectedShellHit _lastHit;
    private static nint _lastForeground;
    internal enum ForegroundKind { Normal, SystemOverlay, Match, StartOrSearch, TaskView }
    private static ForegroundKind _foregroundKind;
    private static long _refreshForegroundAfter;
    private static long _refreshSpecialAfter;
    private static (bool Magnifier, bool Remote) _specialState;

    // 250ms 节流检测 Windows 放大镜活跃态及 RDP / UU 远程活动会话，避免每帧枚举顶层窗口。
    internal static (bool Magnifier, bool Remote) DetectSpecialEnvironment(nint foreground, int x, int y)
    {
        var now = Environment.TickCount64;
        if (now < _refreshSpecialAfter)
            return _specialState;

        var magnifier = IsMagnifierRegistryActive();
        var remote = NativeMethods.GetSystemMetrics(NativeMethods.SmRemoteSession) != 0;
        if (!magnifier || !remote)
        {
            var point = new NativeMethods.Point { X = x, Y = y };
            var name = new StringBuilder(128);
            NativeMethods.EnumWindows((w, _) =>
            {
                if (!NativeMethods.IsWindowVisible(w) || IsWindowCloaked(w))
                    return true;
                if (!magnifier)
                {
                    name.Clear();
                    NativeMethods.GetClassName(w, name, name.Capacity);
                    var cls = name.ToString();
                    if (cls.Equals("MagUIClass", StringComparison.OrdinalIgnoreCase) ||
                        cls.Equals("Screen Magnifier Window", StringComparison.OrdinalIgnoreCase))
                    {
                        magnifier = true;
                    }
                    else if (NativeMethods.GetWindowRect(w, out var r) && r.Right - r.Left >= 200)
                    {
                        NativeMethods.GetWindowThreadProcessId(w, out var mpid);
                        if (mpid != 0 && GetProcessMetadata(mpid).ProcessName
                            .Equals("Magnify", StringComparison.OrdinalIgnoreCase))
                        {
                            magnifier = true;
                        }
                    }
                }
                if (!remote && (w == foreground || IsVisibleAtPoint(w, point)))
                {
                    NativeMethods.GetWindowThreadProcessId(w, out var rpid);
                    if (rpid != 0)
                    {
                        var proc = GetProcessMetadata(rpid).ProcessName;
                        if (proc.Contains("uurc", StringComparison.OrdinalIgnoreCase) ||
                            proc.Contains("uuremote", StringComparison.OrdinalIgnoreCase) ||
                            proc.Contains("uu_remote", StringComparison.OrdinalIgnoreCase) ||
                            proc.Contains("neteaseuu", StringComparison.OrdinalIgnoreCase))
                        {
                            remote = true;
                        }
                    }
                }
                return !magnifier || !remote;
            }, nint.Zero);
        }

        _refreshSpecialAfter = now + 250;
        return _specialState = (magnifier, remote);
    }

    private static bool IsMagnifierRegistryActive()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\ScreenMagnifier", false);
            if (key is null) return false;
            var running = key.GetValue("RunningState") is int r && r != 0;
            var zoom = key.GetValue("Magnification") is int z ? z : 100;
            return running && zoom > 100;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return false;
        }
    }

    // A full-screen flyout can be click-through between widgets. Recheck on
    // focus changes even when the pointer still hits the desktop behind it.
    internal static ForegroundKind ClassifyForeground(nint foreground)
    {
        var now = Environment.TickCount64;
        if (foreground != _lastForeground || now >= _refreshForegroundAfter)
        {
            _lastForeground = foreground;
            _refreshForegroundAfter = now + 250;
            _foregroundKind = ForegroundKind.Normal;
            if (foreground != nint.Zero)
            {
                var name = new StringBuilder(128);
                NativeMethods.GetClassName(foreground, name, name.Capacity);
                NativeMethods.GetWindowThreadProcessId(foreground, out var pid);
                var windowClass = name.ToString();
                var process = pid == 0 ? null : GetProcessMetadata(pid).ProcessName;
                if (CursorVisibilityPolicy.IsMatchWindow(process, windowClass))
                    _foregroundKind = ForegroundKind.Match;
                else if (ProtectedShellClassifier.IsStartOrSearch(process))
                    _foregroundKind = ForegroundKind.StartOrSearch;
                else if (ProtectedShellClassifier.IsTaskView(process, windowClass,
                    ProtectedShellClassifier.IsTaskViewHost(windowClass) && NativeMethods.CoversMonitor(foreground, taskView: true)))
                    _foregroundKind = ForegroundKind.TaskView;
                else if (ProtectedShellClassifier.IsSystemOverlay(process, windowClass))
                    _foregroundKind = ForegroundKind.SystemOverlay;
            }
        }
        return _foregroundKind != ForegroundKind.Normal && NativeMethods.IsWindowVisible(foreground) &&
            !IsWindowCloaked(foreground) ? _foregroundKind : ForegroundKind.Normal;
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
        return ClassifyWindow(window, point, excludedWindow);
    }

    internal static ProtectedShellHit ClassifyWindow(nint window, NativeMethods.Point point, nint overlay = 0)
    {
        var now = Environment.TickCount64;
        if (window == nint.Zero)
            return MissingHit(now);
        if (window == _lastWindow && now < _refreshAfter)
        {
            _lastHitAt = now;
            return _lastHit;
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
        var windowClassText = className.ToString();
        var rootClassText = windowClassText;
        if (window != rootWindow)
        {
            className.Clear();
            NativeMethods.GetClassName(rootWindow, className, className.Capacity);
            rootClassText = className.ToString();
        }

        var threadId = NativeMethods.GetWindowThreadProcessId(window, out var processId);
        if (processId == 0)
            return MissingHit(now);

        _lastHitAt = now;
        var metadata = GetProcessMetadata(processId);
        var elevated = metadata.IsHigherIntegrity;
        var staticOnly = metadata.StaticOnly;
        string? rootProcessName = null;
        var rootProcessId = processId;
        var rootThreadId = threadId;
        if (rootWindow != window)
        {
            rootThreadId = NativeMethods.GetWindowThreadProcessId(rootWindow, out rootProcessId);
            if (rootProcessId != 0 && rootProcessId != processId)
            {
                var root = GetProcessMetadata(rootProcessId);
                rootProcessName = root.ProcessName;
                elevated |= root.IsHigherIntegrity;
                staticOnly |= root.StaticOnly;
            }
        }

        var isExplorerPopup = ProtectedShellClassifier.IsExplorerPopup(
            metadata.ProcessName, windowClassText, rootClassText, rootProcessName);
        _refreshAfter = now + (isExplorerPopup ? PopupRefreshMilliseconds : 500);

        // Win10 can dismiss Start before its taskbar's classic menu becomes
        // hittable. Resolve the menu's own thread, even for hosted children.
        var rootIsMenu = isExplorerPopup && ProtectedShellClassifier.IsExplorerMenu(
            rootProcessName ?? metadata.ProcessName, rootClassText);
        var classic = rootIsMenu || (isExplorerPopup &&
            ProtectedShellClassifier.IsExplorerMenu(metadata.ProcessName, windowClassText));
        var menuPid = rootIsMenu ? rootProcessId : processId;
        bool? ownedByTray = classic
            ? IsTaskbarMenu(rootIsMenu ? rootWindow : window, rootIsMenu ? rootThreadId : threadId, menuPid)
            : null;
        var popupOutsideDesktop = false;
        var startMenuVisible = isExplorerPopup && ownedByTray != true &&
            IsStartMenuVisible(rootWindow, point, out popupOutsideDesktop);

        // Some stacked menus have no owner or desktop-list entry. Carry the
        // tray context only across that direct transition in the same process.
        var fromTray = classic && menuPid != 0 && menuPid == _taskbarProcessId;
        var taskbarMenu = ownedByTray ?? (fromTray && popupOutsideDesktop);
        if (ProtectedShellClassifier.IsTaskbarRoot(rootClassText))
            _taskbarProcessId = rootProcessId;
        else
            _taskbarProcessId = taskbarMenu || (fromTray && startMenuVisible) ? menuPid : 0;

        staticOnly |= WindowsSecuritySurface.IsStaticOnly(
            metadata.ProcessName, windowClassText, rootClassText, rootProcessName) ||
            CursorVisibilityPolicy.IsMatchWindow(metadata.ProcessName, windowClassText) ||
            CursorVisibilityPolicy.IsMatchWindow(rootProcessName, rootClassText);
        var inputHost = ProtectedShellClassifier.MayHaveInputPopup(rootProcessName ?? metadata.ProcessName);
        var floating = (inputHost || (overlay != 0 && !staticOnly && !elevated)) && IsFloatingPopup(rootWindow);
        var isProtectedSurface =
            ProtectedShellClassifier.IsProtectedSurface(
                metadata.ProcessName,
                windowClassText,
                rootClassText,
                startMenuVisible,
                rootProcessName,
                popupOutsideDesktop,
                taskbarMenu,
                inputPopup: inputHost && floating);

        // Unknown IMEs and shared dialog hosts can use any class name.
        // Never classify a whole process or desktop from its popup style.
        var obscured = false;
        if (floating && !isProtectedSurface && !elevated && !staticOnly && overlay != 0)
        {
            _refreshAfter = now + PopupRefreshMilliseconds;
            obscured = IsAboveOverlay(rootWindow, overlay);
        }

        var taskView = ProtectedShellClassifier.IsTaskView(rootProcessName ?? metadata.ProcessName, rootClassText,
            ProtectedShellClassifier.IsTaskViewHost(rootClassText) && NativeMethods.CoversMonitor(rootWindow, taskView: true));
        if (taskView) _refreshAfter = now + PopupRefreshMilliseconds;
        _lastWindow = window;
        return _lastHit = new ProtectedShellHit(isProtectedSurface, elevated, dpi, staticOnly, obscured,
            TaskView: taskView,
            MenuSurface: ProtectedShellClassifier.IsStartOrSearch(metadata.ProcessName) ||
                ProtectedShellClassifier.IsStartOrSearch(rootProcessName));
    }

    private static ProtectedShellHit MissingHit(long now)
    {
        _lastWindow = nint.Zero;
        // Start may disappear one frame before the tray menu becomes
        // hittable. Bridge only that gap, never a positive desktop hit.
        if ((_lastHit.IsProtected || _lastHit.TaskView || _lastHit.IsElevated || _lastHit.StaticOnly || _lastHit.Obscured) &&
            now - _lastHitAt <= 100)
            return _lastHit;
        _taskbarProcessId = 0;
        return _lastHit = new ProtectedShellHit(false, false, NativeMethods.GetDpiForSystem());
    }

    private static bool IsFloatingPopup(nint window) =>
        (NativeMethods.GetWindowLongPtr(window, NativeMethods.GwlStyle).ToInt64() & NativeMethods.WsPopup) != 0 &&
        (NativeMethods.GetWindowLongPtr(window, NativeMethods.GwlExStyle) &
            (NativeMethods.WsExNoActivate | NativeMethods.WsExTopmost)) != 0;

    // Only invoked for the popup actually hit by the pointer, at most once
    // per cache interval. Bound the walk in case the z-order changes mid-read.
    private static bool IsAboveOverlay(nint popup, nint overlay)
    {
        var window = overlay;
        for (var i = 0; i < 16; i++)
        {
            window = NativeMethods.GetWindow(window, NativeMethods.GwHwndPrev);
            if (window == 0 || window == overlay) break;
            if (window == popup) return true;
        }
        return false;
    }

    // null means that Windows supplied no usable owner. Never infer the owner
    // from the foreground app: a menu can keep focus on a different window.
    private static bool? IsTaskbarMenu(nint menu, uint threadId, uint processId)
    {
        var info = new NativeMethods.GuiThreadInfo
        {
            Size = (uint)Marshal.SizeOf<NativeMethods.GuiThreadInfo>()
        };
        var owner = threadId != 0 && NativeMethods.GetGUIThreadInfo(threadId, ref info)
            ? info.MenuOwner : nint.Zero;
        if (owner == nint.Zero || owner == menu)
            owner = NativeMethods.GetWindow(menu, NativeMethods.GwOwner);
        if (owner == nint.Zero) return null;

        var name = new StringBuilder(128);
        // Normalize taskbar children and follow the owners of nested menus.
        for (var i = 0; owner != nint.Zero && i < 8; i++)
        {
            var root = NativeMethods.GetAncestor(owner, NativeMethods.GaRoot);
            if (root == nint.Zero) return null;
            NativeMethods.GetWindowThreadProcessId(root, out var ownerPid);
            if (ownerPid == 0 || ownerPid != processId) return false;
            name.Clear();
            NativeMethods.GetClassName(root, name, name.Capacity);
            if (ProtectedShellClassifier.IsTaskbarRoot(name.ToString())) return true;
            owner = NativeMethods.GetWindow(root, NativeMethods.GwOwner);
        }

        return false;
    }

    internal static string ProcessNameOf(nint window)
    {
        NativeMethods.GetWindowThreadProcessId(window, out var pid);
        return pid == 0 ? "" : GetProcessMetadata(pid).ProcessName;
    }

    private static ProcessMetadata GetProcessMetadata(uint processId)
    {
        // A client can restart or transition into a match while the tray
        // application lives for days. Avoid pinning a reused PID indefinitely.
        var now = Environment.TickCount64;
        lock (CacheSync)
        {
            if (ProcessCache.TryGetValue(processId, out var cached) && now < cached.Expires)
            {
                return cached.Value;
            }
        }

        var metadata = QueryProcessMetadata(processId);
        lock (CacheSync)
        {
            if (ProcessCache.Count >= ProcessCacheLimit)
            {
                ProcessCache.Clear();
            }

            ProcessCache[processId] = (metadata, now + (metadata.ProcessName.Length == 0 ? 2_000 : 15_000));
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
                IsHigherIntegrity: accessDenied && CurrentIntegrityRid < 0x3000u,
                StaticOnly: accessDenied);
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
            // Do not turn a failed integrity query or a SYSTEM window into
            // an animation target just because it is above our own level.
            return new ProcessMetadata(processName, isHigher, integrityRid >= 0x4000u ||
                (integrityRid == 0 && tokenError == 5) ||
                (isHigher && (integrityRid == 0 || processName.Length == 0)));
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
        var onHelper = PointerHostWindow != nint.Zero && window == PointerHostWindow;
        var onOverlay = excludedWindow != 0 && BelongsToWindow(window, excludedWindow);
        if (!onHelper && !onOverlay)
        {
            // A stationary particle layer can be under the cursor after a
            // direction change. Never classify our own transparent popup
            // as the application underneath it.
            if (window == 0 || !HasTransparentExtendedStyle(window)) return window;
            NativeMethods.GetWindowThreadProcessId(window, out var pid);
            if (pid != Environment.ProcessId) return window;
        }

        var candidate = NativeMethods.GetWindow(
            onOverlay ? excludedWindow : window,
            NativeMethods.GwHwndNext);
        for (var i = 0; candidate != nint.Zero && i < 256; i++)
        {
            // A cloaked input host can still be WS_VISIBLE and monitor-sized.
            if (candidate != excludedWindow && candidate != PointerHostWindow &&
                IsVisibleAtPoint(candidate, point) && !HasTransparentExtendedStyle(candidate))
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
        NativeMethods.GetWindowRect(window, out var bounds) &&
        Contains(bounds, point) &&
        !IsWindowCloaked(window);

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
        bool IsHigherIntegrity,
        bool StaticOnly);

    internal readonly record struct ProtectedShellHit(
        bool IsProtected,
        bool IsElevated,
        uint Dpi,
        bool StaticOnly = false,
        bool Obscured = false,
        bool UseOriginalCursor = false,
        bool MenuSurface = false,
        bool TaskView = false)
    {
        public bool CanSendFrames => !StaticOnly && (IsProtected || IsElevated);

        public ProtectedShellHit ForDisplay(ForegroundKind foreground, bool switching, bool fallback,
            bool insideForeground = false)
        {
            // Start's XAML children can briefly hit the window behind the
            // menu. Scope foreground protection to the menu's real bounds.
            var menu = MenuSurface || (foreground == ForegroundKind.StartOrSearch && insideForeground);
            // The compositor can hide both our windows in Task View, even
            // when the helper acknowledged its frame. Use a real cursor slot.
            // Alt+Tab can share the XAML host, but supports the usual overlay.
            var taskView = !switching && (TaskView || foreground == ForegroundKind.TaskView);
            var original = (menu || taskView) && !fallback;
            return this with
            {
                TaskView = taskView,
                IsProtected = IsProtected || taskView || menu || switching || foreground == ForegroundKind.SystemOverlay,
                StaticOnly = StaticOnly || foreground == ForegroundKind.Match ||
                    (Obscured && fallback && !menu && !taskView) || original,
                UseOriginalCursor = UseOriginalCursor || original,
                MenuSurface = menu
            };
        }
    }
}

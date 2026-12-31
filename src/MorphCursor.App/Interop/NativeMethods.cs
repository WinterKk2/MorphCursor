using System.Runtime.InteropServices;
using System.Text;

namespace MorphCursor.App.Interop;

internal static class NativeMethods
{
    internal const int GwlStyle = -16;
    internal const int GwlExStyle = -20;
    internal const nint WsThickFrame = 0x00040000;
    internal const nint WsCaption = 0x00C00000;
    internal const nint WsMaximize = 0x01000000;
    internal const long WsPopup = 0x80000000L;
    internal const nint WsExTopmost = 0x00000008;
    internal const nint WsExTransparent = 0x00000020;
    internal const nint WsExToolWindow = 0x00000080;
    internal const nint WsExLayered = 0x00080000;
    internal const nint WsExNoActivate = 0x08000000;

    internal static readonly nint HwndTopmost = new(-1);
    internal const uint SwpNoSize = 0x0001;
    internal const uint SwpNoMove = 0x0002;
    internal const uint SwpNoActivate = 0x0010;
    internal const uint SwpNoOwnerZOrder = 0x0200;
    internal const uint SwpNoSendChanging = 0x0400;

    internal const uint CursorShowing = 0x00000001;
    internal const int VkLButton = 0x01;
    internal const int VkRButton = 0x02;
    internal const int VkMButton = 0x04;
    internal const int VkXButton1 = 0x05;
    internal const int VkXButton2 = 0x06;
    internal const int VkTab = 0x09;
    internal const int VkMenu = 0x12;
    internal const uint SpiSetCursors = 0x0057;
    internal const uint EventSystemDesktopSwitch = 0x0020;
    internal const uint WinEventOutOfContext = 0x0000;
    internal const uint WinEventSkipOwnProcess = 0x0002;
    internal const uint DesktopReadObjects = 0x0001;
    internal const int UoiName = 2;
    internal const int WmHotKey = 0x0312;
    internal const uint ModAlt = 0x0001;
    internal const uint ModControl = 0x0002;
    internal const uint ModNoRepeat = 0x4000;
    internal const uint VkM = 0x4D;
    internal const uint GaRoot = 2;
    internal const uint GwHwndNext = 2;
    internal const uint GwHwndPrev = 3;
    internal const uint GwOwner = 4;
    internal const uint DwmwaCloaked = 14;
    internal static bool CoversMonitor(nint foreground, bool taskView = false)
    {
        if (!GetWindowRect(foreground, out var windowRect))
        {
            return false;
        }

        var monitor = MonitorFromWindow(
            foreground,
            MonitorDefaultToNearest);
        if (monitor == nint.Zero)
        {
            return false;
        }

        var monitorInfo = new MonitorInfo
        {
            Size = Marshal.SizeOf<MonitorInfo>()
        };
        if (!GetMonitorInfo(monitor, ref monitorInfo))
        {
            return false;
        }

        // Task View can leave the taskbar uncovered or span multiple
        // monitors. Keep the exact test for games and scaling windows.
        if (taskView && CoversWorkArea(windowRect, monitorInfo.WorkBounds)) return true;
        var bounds = monitorInfo.MonitorBounds;
        return Math.Abs(windowRect.Left - bounds.Left) <= 1 &&
               Math.Abs(windowRect.Top - bounds.Top) <= 1 &&
               Math.Abs(windowRect.Right - bounds.Right) <= 1 &&
               Math.Abs(windowRect.Bottom - bounds.Bottom) <= 1;
    }

    internal static bool CoversWorkArea(Rect window, Rect area) =>
        area.Right > area.Left && area.Bottom > area.Top &&
        window.Left <= area.Left + 1 && window.Top <= area.Top + 1 &&
        window.Right >= area.Right - 1 && window.Bottom >= area.Bottom - 1;

    internal const uint MonitorDefaultToNearest = 0x00000002;
    internal const int MdtEffectiveDpi = 0;
    internal const uint ProcessQueryLimitedInformation = 0x1000;
    internal const uint TokenQuery = 0x0008;
    internal const int TokenIntegrityLevel = 25;
    internal const int QunsRunningD3dFullScreen = 3;

    internal delegate bool EnumWindowsProc(nint window, nint parameter);
    internal delegate void WinEventProc(
        nint hook,
        uint eventType,
        nint window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime);

    internal const int IdcArrow = 32512;
    internal const int IdcIBeam = 32513;
    internal const int IdcWait = 32514;
    internal const int IdcCross = 32515;
    internal const int IdcUpArrow = 32516;
    internal const int IdcSizeNwSe = 32642;
    internal const int IdcSizeNeSw = 32643;
    internal const int IdcSizeWe = 32644;
    internal const int IdcSizeNs = 32645;
    internal const int IdcSizeAll = 32646;
    internal const int IdcNo = 32648;
    internal const int IdcHand = 32649;
    internal const int IdcAppStarting = 32650;
    internal const int IdcHelp = 32651;

    [StructLayout(LayoutKind.Sequential)]
    internal struct Point
    {
        internal int X;
        internal int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        internal int Left;
        internal int Top;
        internal int Right;
        internal int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct GuiThreadInfo
    {
        internal uint Size, Flags;
        internal nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        internal Rect CaretRect;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct MonitorInfo
    {
        internal int Size;
        internal Rect MonitorBounds;
        internal Rect WorkBounds;
        internal uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SidAndAttributes
    {
        internal nint Sid;
        internal uint Attributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct TokenMandatoryLabel
    {
        internal SidAndAttributes Label;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct CursorInfo
    {
        internal int Size;
        internal uint Flags;
        internal nint CursorHandle;
        internal Point ScreenPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct IconInfo
    {
        [MarshalAs(UnmanagedType.Bool)]
        internal bool IsIcon;
        internal uint HotspotX;
        internal uint HotspotY;
        internal nint MaskBitmap;
        internal nint ColorBitmap;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetCursorInfo(ref CursorInfo cursorInfo);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetPhysicalCursorPos(out Point point);

    [DllImport("user32.dll", EntryPoint = "LoadCursorW", SetLastError = true)]
    internal static extern nint LoadCursor(nint instance, nint cursorName);

    [DllImport(
        "user32.dll",
        EntryPoint = "LoadCursorFromFileW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    internal static extern nint LoadCursorFromFile(string fileName);

    [DllImport("user32.dll")]
    internal static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetIconInfo(nint iconOrCursor, out IconInfo iconInfo);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern nint CreateIconIndirect(ref IconInfo iconInfo);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern nint CreateCursor(
        nint instance,
        int hotspotX,
        int hotspotY,
        int width,
        int height,
        [In] byte[] andPlane,
        [In] byte[] xorPlane);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyIcon(nint icon);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DestroyCursor(nint cursor);

    [DllImport("gdi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool DeleteObject(nint graphicsObject);

    [DllImport("user32.dll", EntryPoint = "SetSystemCursor", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetSystemCursor(nint cursor, uint cursorId);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SystemParametersInfo(
        uint action,
        uint parameter,
        nint value,
        uint updateFlags);

    // The two user32 DPI exports were added in Windows 10 1607.
    private static bool _hasWindowDpi = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 14393);
    private static bool _hasMonitorDpi = true;

    [DllImport("user32.dll", EntryPoint = "GetDpiForSystem")]
    private static extern uint ReadSystemDpi();

    [DllImport("user32.dll", EntryPoint = "GetDpiForWindow")]
    private static extern uint ReadWindowDpi(nint window);

    internal static uint GetDpiForSystem()
    {
        if (_hasWindowDpi)
        {
            try
            {
                var dpi = ReadSystemDpi();
                if (dpi != 0) return dpi;
            }
            catch (EntryPointNotFoundException) { _hasWindowDpi = false; }
        }
        return LegacyDpi(0);
    }

    internal static uint GetDpiForWindow(nint window)
    {
        if (_hasWindowDpi)
        {
            try { return ReadWindowDpi(window); }
            catch (EntryPointNotFoundException) { _hasWindowDpi = false; }
        }
        return LegacyDpi(window);
    }

    internal static uint LegacyDpi(nint window)
    {
        // The primary display contains desktop coordinate (0, 0).
        var monitor = window == 0 ? MonitorFromPoint(default, MonitorDefaultToNearest)
            : MonitorFromWindow(window, MonitorDefaultToNearest);
        return TryGetMonitorDpi(monitor, out var x, out _) ? x : 96u;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool RegisterHotKey(
        nint window,
        int id,
        uint modifiers,
        uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnregisterHotKey(nint window, int id);

    [DllImport("user32.dll")]
    internal static extern nint WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    internal static extern nint GetAncestor(nint window, uint flags);

    [DllImport("user32.dll")]
    internal static extern nint GetTopWindow(nint parent);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern nint FindWindowEx(nint parent, nint after, string className, string? title);

    [DllImport("user32.dll")]
    internal static extern nint GetWindow(nint window, uint command);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetWindowRect(
        nint window,
        out Rect rectangle);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    internal static extern int GetClassName(
        nint window,
        StringBuilder className,
        int maximumCount);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);

    [DllImport("user32.dll")]
    internal static extern uint GetWindowThreadProcessId(
        nint window,
        out uint processId);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool EnumWindows(
        EnumWindowsProc callback,
        nint parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWindowVisible(nint window);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmGetWindowAttribute(
        nint window,
        uint attribute,
        out int value,
        int valueSize);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    internal static extern nint GetWindowLongPtr(nint window, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    internal static extern nint SetWindowLongPtr(
        nint window,
        int index,
        nint newLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetWindowPos(
        nint window,
        nint insertAfter,
        int x,
        int y,
        int width,
        int height,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern nint SetWinEventHook(
        uint eventMinimum,
        uint eventMaximum,
        nint eventHookModule,
        WinEventProc eventHookProcedure,
        uint processId,
        uint threadId,
        uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UnhookWinEvent(nint eventHook);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern nint OpenInputDesktop(
        uint flags,
        [MarshalAs(UnmanagedType.Bool)] bool inherit,
        uint desiredAccess);

    [DllImport(
        "user32.dll",
        EntryPoint = "GetUserObjectInformationW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetUserObjectInformation(
        nint userObject,
        int index,
        StringBuilder information,
        uint informationLength,
        out uint requiredLength);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseDesktop(nint desktop);

    [DllImport("winmm.dll")]
    internal static extern uint timeBeginPeriod(uint periodMilliseconds);

    [DllImport("winmm.dll")]
    internal static extern uint timeEndPeriod(uint periodMilliseconds);

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    internal static extern nint MonitorFromPoint(Point point, uint flags);

    [DllImport("user32.dll")]
    internal static extern nint MonitorFromWindow(nint window, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo monitorInfo);

    internal static bool TryGetMonitorDpi(nint monitor, out uint x, out uint y)
    {
        x = y = 0;
        if (monitor == 0 || !_hasMonitorDpi) return false;
        try
        {
            return GetDpiForMonitor(monitor, MdtEffectiveDpi, out x, out y) == 0 && x > 0 && y > 0;
        }
        catch (Exception ex) when (ex is EntryPointNotFoundException or DllNotFoundException)
        {
            _hasMonitorDpi = false;
            return false;
        }
    }

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(
        nint monitor,
        int dpiType,
        out uint dpiX,
        out uint dpiY);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern nint OpenProcess(
        uint desiredAccess,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandle,
        uint processId);

    [DllImport(
        "kernel32.dll",
        EntryPoint = "QueryFullProcessImageNameW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool QueryFullProcessImageName(
        nint process,
        uint flags,
        StringBuilder executableName,
        ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(nint handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool OpenProcessToken(
        nint processHandle,
        uint desiredAccess,
        out nint tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetTokenInformation(
        nint tokenHandle,
        int tokenInformationClass,
        nint tokenInformation,
        int tokenInformationLength,
        out int returnLength);

    [DllImport("advapi32.dll")]
    internal static extern nint GetSidSubAuthorityCount(nint sid);

    [DllImport("advapi32.dll")]
    internal static extern nint GetSidSubAuthority(nint sid, uint subAuthority);

    [DllImport("shell32.dll")]
    internal static extern int SHQueryUserNotificationState(out int state);

    internal const uint WdaNone = 0x00000000;
    internal const uint WdaExcludeFromCapture = 0x00000011;
    // WDA_EXCLUDEFROMCAPTURE was added in Windows 10 2004 (Build 19041).
    // Never fall back to WDA_MONITOR (0x1), which turns the overlay into a black box in captures.
    private static readonly bool SupportsExcludeFromCapture = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool SetWindowDisplayAffinity(nint window, uint affinity);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetWindowDisplayAffinity(nint window, out uint affinity);

    internal const int SmRemoteSession = 0x1000;

    [DllImport("user32.dll")]
    internal static extern int GetSystemMetrics(int nIndex);

    internal static bool TrySetExcludeFromCapture(nint window, bool exclude)
    {
        if (window == nint.Zero || !SupportsExcludeFromCapture) return false;
        return SetWindowDisplayAffinity(window, exclude ? WdaExcludeFromCapture : WdaNone);
    }
}

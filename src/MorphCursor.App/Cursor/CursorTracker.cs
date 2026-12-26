using System.Runtime.InteropServices;
using MorphCursor.App.Interop;
using MorphCursor.Core;

namespace MorphCursor.App.Cursor;

internal sealed class CursorTracker
{
    private static readonly int InfoSize = Marshal.SizeOf<NativeMethods.CursorInfo>();
    private readonly IReadOnlyDictionary<nint, CursorState> _knownCursors;

    public CursorTracker()
    {
        _knownCursors = new Dictionary<nint, CursorState>
        {
            [Load(NativeMethods.IdcArrow)] = CursorState.Arrow,
            [Load(NativeMethods.IdcHand)] = CursorState.Link,
            [Load(NativeMethods.IdcIBeam)] = CursorState.Text,
            [Load(NativeMethods.IdcCross)] = CursorState.Crosshair,
            [Load(NativeMethods.IdcWait)] = CursorState.Wait,
            [Load(NativeMethods.IdcAppStarting)] = CursorState.AppStarting,
            [Load(NativeMethods.IdcNo)] = CursorState.Forbidden,
            [Load(NativeMethods.IdcSizeAll)] = CursorState.Move,
            [Load(NativeMethods.IdcSizeWe)] = CursorState.ResizeHorizontal,
            [Load(NativeMethods.IdcSizeNs)] = CursorState.ResizeVertical,
            [Load(NativeMethods.IdcSizeNwSe)] = CursorState.ResizeDiagonalDown,
            [Load(NativeMethods.IdcSizeNeSw)] = CursorState.ResizeDiagonalUp,
            [Load(NativeMethods.IdcUpArrow)] = CursorState.UpArrow,
            [Load(NativeMethods.IdcHelp)] = CursorState.Help
        };
    }

    public bool TryGetSnapshot(out CursorSnapshot snapshot)
    {
        var info = new NativeMethods.CursorInfo
        {
            Size = InfoSize
        };

        if (!NativeMethods.GetCursorInfo(ref info))
        {
            snapshot = default;
            return false;
        }

        var state = _knownCursors.TryGetValue(info.CursorHandle, out var known)
            ? known
            : CursorState.Unknown;
        var isLeftButtonDown =
            (NativeMethods.GetAsyncKeyState(NativeMethods.VkLButton) & 0x8000) != 0;
        var isRightButtonDown =
            (NativeMethods.GetAsyncKeyState(NativeMethods.VkRButton) & 0x8000) != 0;
        var isMiddleButtonDown =
            (NativeMethods.GetAsyncKeyState(NativeMethods.VkMButton) & 0x8000) != 0;

        // GetCursorInfo can return a DPI-virtualized coordinate while the
        // pointer crosses monitors with different scaling. The physical API
        // keeps the spring target continuous in the virtual screen space.
        var position = NativeMethods.GetPhysicalCursorPos(out var physical)
            ? physical
            : info.ScreenPosition;

        snapshot = new CursorSnapshot(
            position.X,
            position.Y,
            state,
            (info.Flags & NativeMethods.CursorShowing) != 0,
            isLeftButtonDown,
            isRightButtonDown,
            info.CursorHandle,
            isMiddleButtonDown);
        return true;
    }

    private static nint Load(int cursorId)
    {
        var handle = NativeMethods.LoadCursor(nint.Zero, cursorId);
        if (handle == nint.Zero)
        {
            throw new InvalidOperationException(
                $"Unable to load standard cursor resource {cursorId}.");
        }

        return handle;
    }
}

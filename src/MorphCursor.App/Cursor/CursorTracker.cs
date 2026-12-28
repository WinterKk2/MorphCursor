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
        var cursors = new Dictionary<nint, CursorState>();
        foreach (var state in Enum.GetValues<CursorState>())
        {
            var id = StandardId(state);
            if (id != 0) cursors[Load(id)] = state;
        }
        _knownCursors = cursors;
    }

    internal static int StandardId(CursorState state) => state switch
    {
        CursorState.Arrow => NativeMethods.IdcArrow,
        CursorState.Link => NativeMethods.IdcHand,
        CursorState.Text => NativeMethods.IdcIBeam,
        CursorState.Crosshair => NativeMethods.IdcCross,
        CursorState.Wait => NativeMethods.IdcWait,
        CursorState.AppStarting => NativeMethods.IdcAppStarting,
        CursorState.Forbidden => NativeMethods.IdcNo,
        CursorState.Move => NativeMethods.IdcSizeAll,
        CursorState.ResizeHorizontal => NativeMethods.IdcSizeWe,
        CursorState.ResizeVertical => NativeMethods.IdcSizeNs,
        CursorState.ResizeDiagonalDown => NativeMethods.IdcSizeNwSe,
        CursorState.ResizeDiagonalUp => NativeMethods.IdcSizeNeSw,
        CursorState.UpArrow => NativeMethods.IdcUpArrow,
        CursorState.Help => NativeMethods.IdcHelp,
        _ => 0
    };

    public bool TryGetSnapshot(out CursorSnapshot snapshot, bool compatibility = false)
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
        // In compatibility mode, keep the virtual desktop's window and
        // pointer coordinates in the same space.
        var position = !compatibility && NativeMethods.GetPhysicalCursorPos(out var physical)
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

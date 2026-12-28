using System.Runtime.InteropServices;
using MorphCursor.App.Cursor;
using MorphCursor.App.Interop;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

internal sealed partial class SystemCursorModeService
{
    private readonly HiddenCursorWatch _hiddenWatch = new();
    private readonly CursorImageProbe _imageProbe = new();

    internal void VerifyHidden(CursorSnapshot snapshot)
    {
        lock (_sync)
        {
            if (_disposed || _mode != SystemCursorMode.Hidden || _originalCursorScheme == null ||
                _guard.HasExited) return;
            _hiddenWatch.Repair(snapshot, Environment.TickCount64,
                static id => NativeMethods.LoadCursor(0, id), _imageProbe.HasInk, HideSlot);
        }
    }

    private static void HideSlot(int id) => Install(id, CreateTransparentCursor());

    // An external scheme reload may replace the pixels without replacing
    // the shared handle. Never hide an application's private cursor. Inspect
    // other slots only after spotting a visible image in the current one.
    internal sealed class HiddenCursorWatch
    {
        private long _retryAfter;

        internal void Repair(CursorSnapshot current, long now, Func<int, nint> load,
            Func<nint, bool> hasInk, Action<int> hide)
        {
            if (now < _retryAfter || !current.IsVisible || current.Handle == 0) return;
            var active = CursorTracker.StandardId(current.State);
            if (active == 0 || load(active) != current.Handle || !hasInk(current.Handle)) return;

            // Bound writes if another cursor utility keeps installing a theme.
            _retryAfter = now + 500;
            hide(active);
            foreach (var id in SystemCursorIds)
            {
                if (id == active) continue;
                var image = load(id);
                if (image != 0 && hasInk(image)) hide(id);
            }
        }
    }

    // Render just the cursor into a private reusable DIB. CURSOR_SHOWING
    // is also set for a completely transparent cursor. Testing the result
    // works with both monochrome AND/XOR masks and alpha cursors at any DPI.
    internal sealed class CursorImageProbe : IDisposable
    {
        private const int Side = 32;
        private const uint Background = 0x00479bd3;
        private nint _dc, _bitmap, _previous, _bits;
        internal readonly Func<nint, bool> HasInk;

        internal CursorImageProbe() => HasInk = DrawAndCheck;

        private unsafe bool DrawAndCheck(nint cursor)
        {
            if (cursor == 0 || (_dc == 0 && !Initialize())) return false;
            var pixels = new Span<uint>((void*)_bits, Side * Side);
            pixels.Fill(Background);
            // Failure is not evidence of visible pixels. Retry at the next check.
            if (!DrawIconEx(_dc, 0, 0, cursor, Side, Side, 0, 0, 3) || !GdiFlush()) return false;
            foreach (uint pixel in pixels)
                if ((pixel & 0x00ffffff) != Background) return true;
            return false;
        }

        private bool Initialize()
        {
            var header = new BitmapInfoHeader
            {
                Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(), Width = Side, Height = -Side,
                Planes = 1, BitCount = 32
            };
            _dc = CreateCompatibleDC(0);
            if (_dc == 0) return false;
            _bitmap = CreateDIBSection(_dc, ref header, 0, out _bits, 0, 0);
            if (_bitmap != 0 && _bits != 0)
            {
                _previous = SelectObject(_dc, _bitmap);
                if (_previous != 0 && _previous != -1) return true;
            }
            Dispose();
            return false;
        }

        public void Dispose()
        {
            if (_previous != 0 && _previous != -1) SelectObject(_dc, _previous);
            if (_dc != 0) DeleteDC(_dc);
            if (_bitmap != 0) NativeMethods.DeleteObject(_bitmap);
            _dc = _bitmap = _previous = _bits = 0;
        }

        [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
        [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint bitmap);
        [DllImport("gdi32.dll")] private static extern bool GdiFlush();
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
        [DllImport("user32.dll")] private static extern bool DrawIconEx(nint dc, int x, int y,
            nint icon, int width, int height, uint frame, nint brush, uint flags);
    }
}

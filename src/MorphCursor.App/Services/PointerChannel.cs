using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

namespace MorphCursor.App.Services;

internal enum PointerFrameState { Inactive, Pending, Presented, Rejected }

// A fixed-size image mailbox, never a command channel. Only the helper can
// acknowledge that the requested shape has actually appeared on screen.
internal sealed class PointerChannel : IDisposable
{
    internal const int Magic = 0x3143504d, MaxSide = 256, Capacity = 64 + 4 * MaxSide * MaxSide;
    internal string Id { get; } = Guid.NewGuid().ToString("N");
    internal string Name => @"Local\MorphCursor.Pointer." + Id;
    private readonly MemoryMappedFile _file;
    private readonly MemoryMappedViewAccessor _view;
    private readonly EventWaitHandle _wake;
    internal Action<int, BitmapSource, int> Submit { get; }
    private int _epoch, _sequence;
    private long _requestedAt;
    internal bool Active { get; private set; }
    internal nint Window => (nint)_view.ReadInt64(48);
    internal bool Ready => _view.ReadInt32(24) == 1;
    internal bool Presented => ReadFrameState() == PointerFrameState.Presented;
    internal bool Rejected => ReadFrameState() == PointerFrameState.Rejected;

    // The host is already running when we submit. Start the deadline once
    // per entry, never on subsequent animation frames in the same epoch.
    internal const int FirstFrameTimeoutMs = 60;
    internal PointerFrameState ReadFrameState(bool wasPresented = false, long? now = null)
    {
        if (!Active) return PointerFrameState.Inactive;
        var ack = _view.ReadInt32(28);
        if (ack == _epoch) return PointerFrameState.Presented;
        if (wasPresented || ack == -_epoch || (now ?? Now) - _requestedAt >= FirstFrameTimeoutMs)
            return PointerFrameState.Rejected;
        return PointerFrameState.Pending;
    }

    [DllImport("kernel32.dll")]
    private static extern long GetTickCount64();
    internal static long Now => GetTickCount64();

    internal PointerChannel()
    {
        Submit = Present;
        _file = MemoryMappedFile.CreateNew(Name, Capacity, MemoryMappedFileAccess.ReadWrite);
        _view = _file.CreateViewAccessor(0, Capacity);
        _wake = new EventWaitHandle(false, EventResetMode.AutoReset, Name + ".Wake");
        _view.Write(4, Environment.ProcessId);
        _view.Write(32, Now);
        _view.Write(0, Magic);
    }

    internal void SetExcludeFromCapture(bool exclude)
    {
        _view.Write(56, exclude ? 1 : 0);
        _wake.Set();
    }

    internal bool Pulse()
    {
        var now = Now;
        _view.Write(32, now);
        return Ready && now - _view.ReadInt64(40) is >= -100 and <= 500;
    }

    internal void Present(int slot, BitmapSource image, int hotspot)
    {
        int side = image.PixelWidth;
        if (side is < 1 or > MaxSide || image.PixelHeight != side ||
            image.Format != PixelFormats.Pbgra32 || hotspot < 0 || hotspot >= side)
            throw new ArgumentException("Invalid pointer image.");
        if (!Active)
        {
            _epoch = _epoch == int.MaxValue ? 1 : _epoch + 1;
            _requestedAt = Now;
            Active = true;
        }
        Publish(image, hotspot);
    }

    // The host reads the cursor position on wake, even when the shape
    // has not changed and there is no new image to copy.
    internal void UpdatePosition()
    {
        if (Active) _wake.Set();
    }

    private unsafe void Publish(BitmapSource? image, int hotspot)
    {
        _view.Write(8, ++_sequence);
        Thread.MemoryBarrier();
        try
        {
            int side = image?.PixelWidth ?? 0;
            _view.Write(12, side);
            _view.Write(16, hotspot);
            _view.Write(20, _epoch);
            if (image == null) return;

            // Capacity is fixed. Present validates dimensions and format before
            // taking the write lock. The host accepts only a stable even sequence.
            var handle = _view.SafeMemoryMappedViewHandle;
            byte* buffer = null;
            handle.AcquirePointer(ref buffer);
            try
            {
                image.CopyPixels(System.Windows.Int32Rect.Empty,
                    (nint)(buffer + _view.PointerOffset + 64), side * side * 4, side * 4);
            }
            finally { handle.ReleasePointer(); }
        }
        catch
        {
            Active = false;
            _view.Write(12, 0);
            throw;
        }
        finally
        {
            Thread.MemoryBarrier();
            _view.Write(8, ++_sequence);
            _wake.Set();
        }
    }

    internal void Hide()
    {
        if (!Active) return;
        Active = false;
        Publish(null, 0);
    }

    internal void Disconnect()
    {
        _view.Write(0, 0);
        _wake.Set();
    }

    public void Dispose()
    {
        Disconnect();
        _wake.Dispose();
        _view.Dispose();
        _file.Dispose();
    }
}

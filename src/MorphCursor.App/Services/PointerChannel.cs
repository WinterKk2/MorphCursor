using System.Drawing;
using System.Drawing.Imaging;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;

namespace MorphCursor.App.Services;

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
    private readonly byte[] _pixels = new byte[4 * MaxSide * MaxSide];
    private int _epoch, _sequence;
    private long _requestedAt;
    internal bool Active { get; private set; }
    internal nint Window => (nint)_view.ReadInt64(48);
    internal bool Ready => _view.ReadInt32(24) == 1;
    internal bool Presented => Active && _view.ReadInt32(28) == _epoch;
    internal bool Rejected => Active && (_view.ReadInt32(28) == -_epoch ||
        (!Presented && Now - _requestedAt > 300));

    [DllImport("kernel32.dll")]
    private static extern long GetTickCount64();
    internal static long Now => GetTickCount64();

    internal PointerChannel()
    {
        _file = MemoryMappedFile.CreateNew(Name, Capacity, MemoryMappedFileAccess.ReadWrite);
        _view = _file.CreateViewAccessor(0, Capacity);
        _wake = new EventWaitHandle(false, EventResetMode.AutoReset, Name + ".Wake");
        _view.Write(4, Environment.ProcessId);
        _view.Write(32, Now);
        _view.Write(0, Magic);
    }

    internal bool Pulse()
    {
        var now = Now;
        _view.Write(32, now);
        return Ready && now - _view.ReadInt64(40) is >= -100 and <= 500;
    }

    internal void Present(int slot, Bitmap image, int hotspot)
    {
        int side = image.Width;
        if (side is < 1 or > MaxSide || image.Height != side || hotspot < 0 || hotspot >= side)
            throw new ArgumentException("Invalid pointer image.");
        var bytes = side * side * 4;
        var data = image.LockBits(new Rectangle(0, 0, side, side),
            ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            if (data.Stride != side * 4) throw new ArgumentException("Unexpected native stride.");
            Marshal.Copy(data.Scan0, _pixels, 0, bytes);
        }
        finally { image.UnlockBits(data); }
        if (!Active)
        {
            _epoch = _epoch == int.MaxValue ? 1 : _epoch + 1;
            _requestedAt = Now;
            Active = true;
        }
        Publish(side, hotspot);
    }

    private void Publish(int side, int hotspot)
    {
        _view.Write(8, ++_sequence);
        Thread.MemoryBarrier();
        _view.Write(12, side);
        _view.Write(16, hotspot);
        _view.Write(20, _epoch);
        if (side > 0) _view.WriteArray(64, _pixels, 0, side * side * 4);
        Thread.MemoryBarrier();
        _view.Write(8, ++_sequence);
        _wake.Set();
    }

    internal void Hide()
    {
        if (!Active) return;
        Active = false;
        Publish(0, 0);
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

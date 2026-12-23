using System.Runtime.InteropServices;

namespace MorphCursor.App.Interop;

// Listen only during a running effect. Check down flags, never interpret or
// persist a key identity. Do not suppress input to the foreground application.
internal sealed class FinderInterrupt
{
    internal const int WmInput = 0x00FF;
    private const uint InputSink = 0x100, Remove = 1, Input = 0x10000003;
    private readonly Device[] _devices = [new() { Page=1, Usage=2 }, new() { Page=1, Usage=6 }];
    private bool _listening;

    internal void Listen(nint hwnd)
    {
        var active = hwnd != 0;
        if (active == _listening) return;
        for (int i=0; i<_devices.Length; i++)
        {
            _devices[i].Target = hwnd;
            _devices[i].Flags = active ? InputSink : Remove;
        }
        if (RegisterRawInputDevices(_devices, (uint)_devices.Length, (uint)Marshal.SizeOf<Device>()))
            _listening = active;
    }

    internal bool Pressed(nint handle)
    {
        if (!_listening) return false;
        uint size = (uint)Marshal.SizeOf<Packet>();
        uint headerSize = (uint)(8 + 2 * IntPtr.Size);
        var read = GetRawInputData(handle, Input, out var packet, ref size, headerSize);
        return read != uint.MaxValue && read >= headerSize + 6 &&
            IsDown(packet.Type, packet.KeyboardFlags, packet.MouseButtonFlags);
    }

    internal static bool IsDown(uint type, ushort keyboardFlags, ushort mouseButtonFlags) =>
        type switch
        {
            0 => (mouseButtonFlags & 0x0155) != 0, // buttons 1-5, no wheel or motion
            1 => (keyboardFlags & 1) == 0, // ignore key up
            _ => false
        };

    [StructLayout(LayoutKind.Sequential)]
    private struct Device
    {
        internal ushort Page, Usage;
        internal uint Flags;
        internal nint Target;
    }

    // RAWINPUTHEADER followed by the 24-byte mouse/keyboard union.
    [StructLayout(LayoutKind.Sequential)]
    private struct Packet
    {
        internal uint Type, Size;
        internal nint Device, Parameter;
        internal ushort Reserved, KeyboardFlags, MouseButtonFlags, Padding;
        internal long Unused1, Unused2;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterRawInputDevices([In] Device[] devices, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint raw, uint command, out Packet data,
        ref uint size, uint headerSize);
}

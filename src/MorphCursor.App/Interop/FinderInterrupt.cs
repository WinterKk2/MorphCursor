using System.Runtime.InteropServices;
using MorphCursor.Core;

namespace MorphCursor.App.Interop;

// Share the existing registration between effects and opt-in statistics.
// INPUTSINK observes events without suppressing normal foreground input.
internal sealed class FinderInterrupt
{
    internal const int WmInput = 0x00FF;
    private const uint InputSink = 0x100, Remove = 1, Input = 0x10000003;
    private const ushort MouseUsage = 2, KeyboardUsage = 6, VerticalWheel = 0x0400;
    private static readonly uint DeviceSize = (uint)Marshal.SizeOf<Device>();
    private static readonly uint PacketSize = (uint)Marshal.SizeOf<Packet>();
    private static readonly uint HeaderSize = (uint)(8 + 2 * IntPtr.Size);
    private readonly RegisterDevice _register;
    private nint _mouseTarget, _keyboardTarget;
    private bool _mouse, _keyboard;
    private int _winHeld;
    private KeyStatistics? _statistics, _mouseStatistics;
    internal Func<bool>? CanCount { get; set; }
    internal Action<KeyStatistics, nint, int, int>? RelativeMotion { get; set; }
    internal bool Counting => _statistics?.Enabled == true;
    internal bool CountingMouse => _mouseStatistics?.MouseEnabled == true;

    internal FinderInterrupt() : this(RegisterRawInputDevices) { }
    internal FinderInterrupt(RegisterDevice register) => _register = register;

    internal void Listen(nint hwnd, bool mouse = false, bool keyboard = false, KeyStatistics? statistics = null)
    {
        var countMouse = statistics?.MouseEnabled == true;
        _mouse = SetTarget(ref _mouseTarget, MouseUsage, mouse || countMouse ? hwnd : 0);
        var nextMouse = _mouse && countMouse ? statistics : null;
        if (nextMouse != _mouseStatistics) _mouseStatistics?.ReleaseMouse();
        _mouseStatistics = nextMouse;
        var counting = statistics?.Enabled == true;
        var target = keyboard || counting ? hwnd : 0;
        if (_keyboardTarget != target) _winHeld = 0;
        _keyboard = SetTarget(ref _keyboardTarget, KeyboardUsage, target);
        var next = _keyboard && counting ? statistics : null;
        if (next != _statistics) _statistics?.ReleaseHeld();
        _statistics = next;
    }

    private bool SetTarget(ref nint registered, ushort usage, nint target)
    {
        if (registered != target)
        {
            var device = new Device
            {
                Page = 1, Usage = usage, Target = target,
                Flags = target == 0 ? Remove : InputSink
            };
            if (_register(in device, 1, DeviceSize)) registered = target;
        }
        // Stop accepting queued packets even if removal failed. Retain the
        // old registration target so a subsequent Listen can retry removal.
        return target != 0 && target == registered;
    }

    internal bool Read(nint handle, out bool pressed, out int wheelDelta, out byte key, out int holdId,
        bool keycaps = false, bool showLetters = false, bool symbolsOnly = false) =>
        Read(handle, out pressed, out wheelDelta, out key, out holdId, out _, keycaps, showLetters, symbolsOnly);

    internal bool Read(nint handle, out bool pressed, out int wheelDelta, out byte key, out int holdId,
        out ushort virtualKey, bool keycaps = false, bool showLetters = false, bool symbolsOnly = false)
    {
        holdId = 0;
        virtualKey = 0;
        if (handle == 0 || (!_mouse && !_keyboard))
        {
            pressed = false;
            key = 0;
            wheelDelta = 0;
            return false;
        }

        uint size = PacketSize;
        var read = GetRawInputData(handle, Input, out var packet, ref size, HeaderSize);
        if (packet.Type == 1 && read >= HeaderSize + 16 && read <= PacketSize && packet.Size == read)
            virtualKey = packet.VirtualKey;
        return DecodeFeedback(in packet, read, out pressed, out wheelDelta, out key, out holdId,
            keycaps, showLetters, symbolsOnly);
    }

    internal bool DecodeFeedback(in Packet packet, uint read, out bool pressed, out int wheelDelta,
        out byte key, out int holdId, bool keycaps, bool showLetters, bool symbolsOnly)
    {
        var signal = Decode(in packet, read, out pressed, out wheelDelta, out key, keycaps, showLetters, symbolsOnly);
        holdId = 0;
        if (!_keyboard || !keycaps || packet.Type != 1 || read < HeaderSize + 16 || read > PacketSize ||
            packet.Size != read || !KeycapFrame.IsKey(packet.VirtualKey) || packet.Reserved == 0xff)
            return signal;
        bool up = (packet.KeyboardFlags & 1) != 0;
        // Pause can arrive with no break code. Keep its one-shot behavior.
        if (packet.VirtualKey == 0x13 || (!up && !signal)) return signal;
        // MakeCode + extended flag distinguishes keypad Enter, left/right
        // modifiers and keys whose display labels are identical or masked.
        holdId = (packet.Reserved == 0 ? 0x10000 + packet.VirtualKey : packet.Reserved) |
            ((packet.KeyboardFlags & 6) << 17);
        return signal || up;
    }

    // Only signal the caller for visual changes. Movement and releases are
    // common on high-polling-rate mice and should not wake the renderer.
    internal bool Decode(in Packet packet, uint read, out bool pressed, out int wheelDelta, out byte key,
        bool keycaps = false, bool showLetters = false, bool symbolsOnly = false)
    {
        pressed = false;
        key = 0;
        wheelDelta = 0;
        if (read > PacketSize || read < HeaderSize || packet.Size != read) return false;
        if (packet.Type == 0 && _mouse && read >= HeaderSize + 24)
        {
            var flags = packet.MouseButtonFlags;
            pressed = IsDown(0, 0, flags);
            if (_mouseStatistics is { MouseEnabled: true } stats)
            {
                if (pressed || (flags & 0x0c00) != 0)
                    stats.CountMouse(flags, packet.MouseButtonData, DateOnly.FromDateTime(DateTime.Now));
                // RAWMOUSE.usFlags shares offset 0 with RAWKEYBOARD.MakeCode.
                // Absolute positions (tablets, remote sessions) aren't sensor deltas.
                if ((packet.Reserved & 1) == 0 && (packet.DeltaX != 0 || packet.DeltaY != 0))
                    RelativeMotion?.Invoke(stats, packet.Device, packet.DeltaX, packet.DeltaY);
            }
            if ((flags & VerticalWheel) != 0) wheelDelta = packet.MouseButtonData;
            return pressed || wheelDelta != 0;
        }
        // Finder interruption needs only the down flag. Keycaps use a
        // bounded display label, never translated characters or IME text.
        if (packet.Type == 1 && _keyboard && read >= HeaderSize + 16)
        {
            // Discard keyboard overrun, fake extended prefixes and unassigned
            // menu-mask VKs before they can become an extra anonymous cap.
            var vk = packet.VirtualKey;
            if (!KeycapFrame.IsKey(vk) || packet.Reserved == 0xff) return false;
            pressed = IsDown(1, packet.KeyboardFlags, 0);
            if (vk is 0x5b or 0x5c)
            {
                // Win opens Start on release. Only coalesce repeated makes
                // for that physical side, never time-filter the next press.
                var bit = 1 << (vk - 0x5b);
                if (pressed && (_winHeld & bit) != 0)
                {
                    pressed = false;
                    return false;
                }
                _winHeld = pressed ? _winHeld | bit : _winHeld & ~bit;
            }
            if (_statistics is { Enabled: true } counts)
                counts.CountKey(packet.VirtualKey, packet.KeyboardFlags, packet.Reserved,
                    pressed ? DateOnly.FromDateTime(DateTime.Now) : default,
                    pressed && (CanCount?.Invoke() ?? true));
            if (pressed && keycaps)
                key = symbolsOnly ? KeycapFrame.Mask : KeycapFrame.Select(packet.VirtualKey, showLetters);
        }
        return pressed;
    }

    internal static bool IsDown(uint type, ushort keyboardFlags, ushort mouseButtonFlags) =>
        type switch
        {
            0 => (mouseButtonFlags & 0x0155) != 0, // buttons 1-5, no wheel or motion
            1 => (keyboardFlags & 1) == 0, // ignore key up
            _ => false
        };

    [StructLayout(LayoutKind.Sequential)]
    internal struct Device
    {
        internal ushort Page, Usage;
        internal uint Flags;
        internal nint Target;
    }

    // RAWINPUTHEADER followed by the 24-byte mouse/keyboard union.
    [StructLayout(LayoutKind.Sequential)]
    internal struct Packet
    {
        internal uint Type, Size;
        internal nint Device, Parameter;
        internal ushort Reserved, KeyboardFlags, MouseButtonFlags;
        internal short MouseButtonData;
        // RAWKEYBOARD.VKey and RAWMOUSE.usButtonData share union offset 6.
        internal readonly ushort VirtualKey => unchecked((ushort)MouseButtonData);
        internal uint RawButtons;
        internal int DeltaX, DeltaY;
        internal uint ExtraInformation;
    }

    internal delegate bool RegisterDevice(in Device device, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern bool RegisterRawInputDevices(in Device device, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint raw, uint command, out Packet data,
        ref uint size, uint headerSize);
}

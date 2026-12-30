using System.Runtime.InteropServices;
using MorphCursor.App.Interop;
using MorphCursor.Core;
using Packet = MorphCursor.App.Interop.FinderInterrupt.Packet;

// Synthetic packets and a fake registrar only. No live devices or input.
internal static class RawFeedbackTests
{
    internal static void Run()
    {
        var header = (uint)(8 + 2 * IntPtr.Size);
        var mouseSize = header + 24;
        var keyboardSize = header + 16;
        Check(Marshal.SizeOf<Packet>() == mouseSize &&
            Marshal.OffsetOf<Packet>(nameof(Packet.KeyboardFlags)).ToInt64() == header + 2 &&
            Marshal.OffsetOf<Packet>(nameof(Packet.MouseButtonFlags)).ToInt64() == header + 4 &&
            Marshal.OffsetOf<Packet>(nameof(Packet.MouseButtonData)).ToInt64() == header + 6 &&
            Marshal.OffsetOf<Packet>(nameof(Packet.DeltaX)).ToInt64() == header + 12 &&
            Marshal.OffsetOf<Packet>(nameof(Packet.DeltaY)).ToInt64() == header + 16,
            "RAWINPUT field layout");

        var requests = new List<(ushort Usage, nint Target)>();
        var accept = true;
        bool Register(in FinderInterrupt.Device device, uint count, uint size)
        {
            Check(count == 1 && size == 8 + IntPtr.Size && device.Page == 1, "device registration");
            Check(device.Flags == (device.Target == 0 ? 1u : 0x100u), "remove or input sink only");
            requests.Add((device.Usage, device.Target));
            return accept;
        }

        var input = new FinderInterrupt(Register);
        void Expect(Packet sample, bool down = false, int wheel = 0, bool key = false, uint? read = null)
        {
            var signal = input.Decode(in sample, read ?? sample.Size, out var pressed, out var delta, out var code, keycaps: true);
            Check(signal == (down || wheel != 0) && pressed == down && delta == wheel && (code != 0) == key,
                $"raw feedback decoding type={sample.Type} flags={sample.KeyboardFlags} vk={sample.VirtualKey:X} signal={signal}");
        }

        var mouse = new Packet { Type = 0, Size = mouseSize, MouseButtonFlags = 0x400 };
        var keyboard = new Packet { Type = 1, Size = keyboardSize, MouseButtonData = 0x20 };
        input.Listen(12);
        Check(requests.Count == 0 && !input.Read(1, out var p, out var d, out var k, out _) &&
            !p && k == 0 && d == 0, "no input subscriptions by default");
        Expect(keyboard);
        input.Listen(12, mouse: true);
        input.Listen(12, mouse: true);
        Check(requests.Count == 1 && requests[0] == (2, 12), "mouse only, no duplicate registration");
        Check(!input.Read(0, out p, out d, out k, out _) && !p && k == 0 && d == 0, "invalid handle");
        Expect(keyboard);
        foreach (short value in new short[] { 120, -120, 1, -1, 15, -30, 240, short.MinValue, short.MaxValue })
            Expect(mouse with { MouseButtonData = value }, wheel: value);
        Expect(mouse); // zero wheel
        Expect(mouse with { MouseButtonFlags = 0, MouseButtonData = 120 });
        Expect(mouse with { MouseButtonFlags = 0x800, MouseButtonData = -120 }); // horizontal
        Expect(mouse with { MouseButtonFlags = 0x401, MouseButtonData = -15 }, down: true, wheel: -15);
        // Ten seconds of 8 kHz movement must never request a feedback frame.
        var movement = mouse with { MouseButtonFlags = 0 };
        var baseline = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 80_000; i++)
        {
            movement.DeltaX = i;
            Check(!input.Decode(in movement, mouseSize, out _, out _, out _), "spurious feedback");
        }
        Check(GC.GetAllocatedBytesForCurrentThread() == baseline, "mouse packet processing allocated");
        for (var button = 0; button < 5; ++button)
        {
            Expect(mouse with { MouseButtonFlags = (ushort)(1 << (2 * button)) }, down: true);
            Expect(mouse with { MouseButtonFlags = (ushort)(2 << (2 * button)) });
        }

        input.Listen(12, mouse: true, keyboard: true);
        Check(requests.Count == 2 && requests[^1] == (6, 12), "add keyboard independently");
        var a = keyboard with { MouseButtonData = 0x41 };
        Check(input.Decode(in a, keyboardSize, out p, out d, out k) && p && k == 0, "finder ignores identity");
        Check(input.Decode(in a, keyboardSize, out _, out _, out k, true) && k == KeycapFrame.Mask, "masked by default");
        Check(input.Decode(in a, keyboardSize, out _, out _, out k, true, true) && k == 'A', "opt-in label");
        Check(input.Decode(in a, keyboardSize, out _, out _, out k, true, true, true) &&
            k == KeycapFrame.Mask, "symbol mode only needs a press");
        foreach (var (vk, label) in new[] { (0x0d, "Enter"), (0x26, "↑"), (0xa3, "Ctrl"), (0x7b, "F12"),
            (0x20, "Space"), (0x34, ""), (0x61, ""), (0xe7, ""), (0xffff, "") })
            Check(new KeycapFrame(KeycapFrame.Select(vk, false)).Label == label, "safe key names");
        foreach (ushort flags in new ushort[] { 0, 2, 4 })
        {
            Expect(keyboard with { KeyboardFlags = flags }, down: true, key: true);
            Expect(keyboard with { KeyboardFlags = (ushort)(flags | 1) });
        }
        int Transition(ushort flags)
        {
            var enter = keyboard with { MouseButtonData = 13, Reserved = 28, KeyboardFlags = flags };
            Check(input.DecodeFeedback(in enter, keyboardSize, out var down, out _, out var glyph, out var id,
                true, false, true) && down == ((flags & 1) == 0) && glyph == (down ? KeycapFrame.Mask : 0),
                "anonymous key transitions");
            return id;
        }
        var mainEnter = Transition(0);
        var padEnter = Transition(2);
        Check(mainEnter != 0 && mainEnter != padEnter && mainEnter == Transition(1) && padEnter == Transition(3),
            "extended and regular Enter have independent releases");
        var win = keyboard with { MouseButtonData = 0x5b, KeyboardFlags = 2 };
        Expect(win, down: true, key: true);
        Expect(win);
        foreach (short mask in new short[] { 0, 7, 0xe8, 0xff, -120 })
            Expect(keyboard with { MouseButtonData = mask });
        Expect(win with { Reserved = 0xff });
        Expect(a, down: true, key: true);
        Expect(a, down: true, key: true);
        Expect(win with { MouseButtonData = 0x5c }, down: true, key: true);
        Expect(win with { KeyboardFlags = 3 });
        Expect(win, down: true, key: true);
        Expect(win with { KeyboardFlags = 3 });
        Expect(win with { MouseButtonData = 0x5c, KeyboardFlags = 3 });
        Expect(keyboard with { Size = keyboardSize - 1 });
        Expect(keyboard, read: uint.MaxValue);
        Expect(keyboard, read: 0);
        Expect(keyboard, read: mouseSize);
        Expect(mouse with { Size = mouseSize - 1, MouseButtonFlags = 1 });
        Expect(mouse with { Size = mouseSize + 1, MouseButtonFlags = 1 });
        Expect(mouse with { Type = 2, MouseButtonFlags = 1 });

        input.Listen(12, keyboard: true);
        Check(requests.Count == 3 && requests[^1] == (2, 0), "remove mouse only");
        Expect(mouse with { MouseButtonData = 120 });
        Expect(keyboard, down: true, key: true);
        input.Listen(13, keyboard: true);
        Check(requests[^1] == (6, 13), "new window handle");
        accept = false;
        input.Listen(0, mouse: true, keyboard: true);
        Check(requests[^1] == (6, 0), "zero handle forces removal");
        Expect(keyboard); // even a queued packet must be ignored after opt-out
        accept = true;
        input.Listen(0);
        input.Listen(0);
        Check(requests.Count == 6 && requests[^1] == (6, 0), "retry failed removal once");
        accept = false;
        input.Listen(12, keyboard: true);
        Expect(keyboard);
        accept = true;
        input.Listen(12, mouse: true, keyboard: true);
        Expect(keyboard, down: true, key: true);
        input.Listen(0);
        Check(requests[^2] == (2, 0) && requests[^1] == (6, 0), "remove both devices");
    }

    internal static void Statistics()
    {
        var registrations = 0;
        var input = new FinderInterrupt((in FinderInterrupt.Device d, uint n, uint size) =>
        {
            registrations++;
            return d.Usage == 6;
        });
        var day = DateOnly.FromDateTime(DateTime.Now);
        var stats = new KeyStatistics(day);
        uint bytes = (uint)(8 + 2 * IntPtr.Size + 16);
        byte Send(int vk, ushort flags = 0, ushort scan = 0, bool effects = false)
        {
            var packet = new Packet { Size = bytes, Type = 1, KeyboardFlags = flags,
                Reserved = scan, MouseButtonData = (short)vk };
            input.Decode(in packet, bytes, out _, out _, out byte code, effects);
            return code;
        }
        input.Listen(1, statistics: stats);
        Send(65);
        Check(!stats.Enabled && registrations == 0 && stats.All[65] == 0, "off by default");
        stats.SetEnabled(true);
        input.Listen(1, statistics: stats);
        for (int i = 0; i < 100; i++) Check(Send(65) == 0, "statistics do not reveal key");
        Check(input.Counting && registrations == 1 && stats.All[65] == 1, "typematic ignored");
        Send(65, 1); Send(65); Send(65, 1);
        Send(0x10, 0, 0x2a); Send(0x10, 0, 0x36);
        Send(0x11); Send(0x11, 2); Send(0xff);
        Check(stats.Today[65] == 2 && stats.Today[160] == 1 && stats.Today[161] == 1 &&
            stats.Today[162] == 1 && stats.Today[163] == 1 && stats.Today[255] == 0, "modifiers and release");
        input.CanCount = () => false;
        Send(66);
        input.CanCount = () => true;
        Send(66); Send(66, 1);
        Check(stats.All[66] == 0, "blocked initial press stays blocked through repeats");
        input.Listen(1, keyboard: true, statistics: stats);
        Check(Send(66, effects: true) == KeycapFrame.Mask && registrations == 1 && stats.All[66] == 1,
            "shared registration without changing keycap privacy");
        stats.SetEnabled(false);
        input.Listen(1, keyboard: true, statistics: stats);
        Check(Send(67, effects: true) == KeycapFrame.Mask && stats.All[67] == 0, "stop counting only");
        stats.SetEnabled(true);
        input.Listen(1, statistics: stats);
        input.Listen(0);
        Send(68);
        Check(stats.All[68] == 0 && !input.Counting && registrations == 2, "paused release");
        stats.CountKey(65, 0, 0, day.AddDays(1), true);
        Check(stats.Today[65] == 1 && stats.Today[66] == 0 && stats.All[65] == 3 && stats.All[66] == 1,
            "local date rollover");
        var restored = new KeyStatistics(day);
        Check(restored.Restore(stats.Snapshot(), day.AddDays(2)) && restored.Enabled &&
            restored.Today[65] == 0 && restored.All[65] == 3, "next-day restart");
        stats.Reset();
        Check(!stats.Today.ContainsAnyExcept(0L) && !stats.All.ContainsAnyExcept(0L) && stats.Enabled,
            "clear without changing permission");
    }

    internal static void MouseStatistics()
    {
        var registrations = 0;
        var input = new FinderInterrupt((in FinderInterrupt.Device d, uint n, uint size) =>
        {
            ++registrations;
            return d.Usage == 2;
        });
        var day = DateOnly.FromDateTime(DateTime.Now);
        var stats = new KeyStatistics(day);
        uint bytes = (uint)(8 + 2 * IntPtr.Size + 24);
        int Send(ushort flags, short delta = 0)
        {
            var packet = new Packet { Type = 0, Size = bytes, MouseButtonFlags = flags, MouseButtonData = delta };
            input.Decode(in packet, bytes, out _, out int wheel, out _);
            return wheel;
        }
        input.Listen(1, statistics: stats);
        Send(1);
        Check(registrations == 0 && !stats.MouseEnabled && stats.MouseAll[0] == 0, "default off");
        stats.SetMouseEnabled(true);
        input.Listen(1, statistics: stats);
        Check(input.CountingMouse && !input.Counting && registrations == 1, "mouse independent of keyboard and effects");
        var revision = stats.MouseRevision;
        Send(0); Send(0x2aa); Send(0x0400, 35);
        Check(stats.MouseRevision == revision, "motion, releases and partial scroll do not dirty the store");
        Send(0x155);
        Check(stats.MouseRevision == revision + 1 && stats.Revision == 0, "mouse updates do not refresh keyboard ranking");
        Send(1); Send(4); Send(4); Send(0x40);
        Check(stats.MouseToday[..5].SequenceEqual(new long[] { 2, 3, 1, 2, 1 }), "simultaneous and individual clicks");
        input.Listen(1, mouse: true, statistics: stats);
        Send(0x400, -60); Send(0x400, 85); Send(0x400, -60);
        Check(Send(0x400, -240) == -240 && Send(0x800, 240) == 0, "vertical effect delta unchanged");
        Send(0x800, -360);
        Check(registrations == 1 && stats.MouseToday[5..].SequenceEqual(new long[] { 1, 3, 3, 2 }),
            "independent wheel directions and multi-notch packets");
        Send(0x400, 90);
        input.Listen(1, mouse: true);
        Send(1);
        input.Listen(1, mouse: true, statistics: stats);
        Send(0x400, 30);
        Check(stats.MouseAll[0] == 2 && stats.MouseAll[5] == 1, "pause while effects remain registered");
        stats.SetMouseEnabled(false);
        input.Listen(1, mouse: true, statistics: stats);
        Check(!input.CountingMouse && Send(0x400, 120) == 120 && stats.MouseAll[5] == 1, "opt out leaves effects active");
        stats.SetMouseEnabled(true);
        stats.CountMouse(0x400, 90, day);
        stats.CountMouse(0x400, 30, day.AddDays(1));
        Check(!stats.MouseToday.ContainsAnyExcept(0L) && stats.MouseAll[5] == 1, "new day clears fractions and daily totals");
        stats.CountMouse(0x400, short.MinValue, day.AddDays(1));
        Check(stats.MouseToday[6] == 273, "signed delta minimum");
        var snapshot = stats.Snapshot();
        Check(!stats.Restore(snapshot with { Mouse = new(true, [1], [1]) }, day), "reject malformed mouse arrays");
        snapshot.Mouse!.All[0] = -1;
        Check(!stats.Restore(snapshot, day) && stats.MouseAll[0] == 2, "validate before replacing either histogram");
        Check(stats.Restore(snapshot with { Mouse = null }, day) && !stats.MouseEnabled &&
            !stats.MouseAll.ContainsAnyExcept(0L), "legacy keyboard data does not enable mouse");
    }

    internal static void MouseTravel()
    {
        var today = new DateOnly(2026, 12, 28);
        var stats = new KeyStatistics(today);
        stats.SamplePointer(10, 10, today);
        stats.SetMouseEnabled(true);
        stats.SamplePointer(-3, -4, today);
        stats.SamplePointer(0, 0, today);
        stats.SamplePointer(0, 0, today);
        stats.SamplePointer(-3, -4, today);
        Check(stats.TodayTravel.Pixels == 10, "diagonal round trip across monitor origin");
        stats.ReleaseMouse();
        stats.SamplePointer(2048, 500, today);
        stats.SamplePointer(2051, 504, today);
        Check(stats.AllTravel.Pixels == 15, "do not join across pause");
        stats.CountRelative(2600, today);
        Check(stats.TodayTravel.Metres == 0, "unknown resolution is not a guessed DPI");
        stats.SetFallbackDpi(800);
        stats.CountRelative(800, today);
        stats.SetDetectedDpi(2600);
        stats.CountRelative(2600, today);
        stats.SetDetectedDpi(400);
        stats.CountRelative(400, today);
        Check(Math.Abs(stats.AllTravel.Metres - .0762) < 1e-10, "preserve segments under DPI changes");
        var tomorrow = today.AddDays(1);
        stats.SamplePointer(0, 0, tomorrow);
        Check(stats.TodayTravel == default && stats.AllTravel.Pixels == 15, "midnight does not connect samples");
        var snapshot = stats.Snapshot();
        Check(!stats.Restore(snapshot with { Mouse = snapshot.Mouse! with { AllTravel = new(double.NaN, 1) } },
            tomorrow), "invalid distance rejected");
        Check(stats.Restore(snapshot, tomorrow) && stats.FallbackDpi == 800 && stats.DetectedDpi == 0, "restore totals only");
        stats.SamplePointer(100, 100, tomorrow);
        Check(stats.TodayTravel.Pixels == 0, "no distance across restart");
        stats.ResetMouse();
        var input = new FinderInterrupt((in FinderInterrupt.Device d, uint n, uint size) => true);
        input.RelativeMotion = (s, _, x, y) => s.CountRelative(KeyStatistics.Length(x, y), tomorrow);
        input.Listen(1, statistics: stats);
        var packet = new Packet { Type = 0, Size = (uint)Marshal.SizeOf<Packet>(), DeltaX = 3, DeltaY = -4 };
        input.Decode(packet with { Reserved = 1 }, packet.Size, out _, out _, out _);
        Check(stats.TodayTravel == default, "absolute device coordinates ignored");
        input.Decode(packet, packet.Size, out _, out _, out _);
        stats.ResetMouse();
        var baseline = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 80000; i++)
            Check(!input.Decode(in packet, packet.Size, out _, out _, out _), "movement woke renderer");
        Check(baseline == GC.GetAllocatedBytesForCurrentThread() && Math.Abs(stats.AllTravel.Metres - 12.7) < 1e-8,
            "8 kHz synthetic motion without allocation or lost distance");
        stats.SetMouseEnabled(false);
        stats.SamplePointer(17, 22, tomorrow);
        stats.CountRelative(800, tomorrow);
        Check(Math.Abs(stats.AllTravel.Metres - 12.7) < 1e-8 && stats.AllTravel.Pixels == 0, "disabled");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

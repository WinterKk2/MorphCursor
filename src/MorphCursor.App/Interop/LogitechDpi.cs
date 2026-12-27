using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MorphCursor.App.Interop;

// Corded G502 HERO only. Query HID++ 2.0 on the vendor collection, never
// the mouse/keyboard collection. No profile selection, writes to onboard
// storage, driver installation or dependency on G HUB configuration files.
internal static class LogitechDpi
{
    private const string Prefix = @"\\?\HID#VID_046D&PID_C08B&MI_";
    private const uint DeviceName = 0x20000007, DeviceInfo = 0x2000000b;

    [StructLayout(LayoutKind.Sequential)]
    private struct Device { public nint Handle; public uint Type; }
    [StructLayout(LayoutKind.Sequential, Size = 32)]
    private struct Info
    {
        public uint Size, Type, Vendor, Product, Version;
        public ushort Page, Usage;
    }

    [DllImport("user32.dll")]
    private static extern uint GetRawInputDeviceList([Out] Device[]? list, ref uint count, uint size);
    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint GetName(nint device, uint command, StringBuilder name, ref uint size);
    [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW", ExactSpelling = true)]
    private static extern uint GetInfo(nint device, uint command, ref Info info, ref uint size);

    private static string? Name(nint device)
    {
        var name = new StringBuilder(512);
        var length = (uint)name.Capacity;
        return GetName(device, DeviceName, name, ref length) == uint.MaxValue ? null : name.ToString();
    }

    internal static bool Supports(nint mouse) =>
        mouse != 0 && Name(mouse)?.StartsWith(Prefix + "00#", StringComparison.OrdinalIgnoreCase) == true;

    // Ambiguous if two identical mice are connected. Never guess which
    // vendor collection belongs to the moving mouse.
    internal static string? FindInterface()
    {
        uint count = 0, stride = (uint)Marshal.SizeOf<Device>();
        if (GetRawInputDeviceList(null, ref count, stride) != 0 || count is 0 or > 4096) return null;
        var list = new Device[count];
        var read = GetRawInputDeviceList(list, ref count, stride);
        if (read > list.Length) return null;
        string? result = null;
        for (int i = 0; i < read; ++i)
        {
            if (list[i].Type != 2) continue;
            uint size = (uint)Marshal.SizeOf<Info>();
            var info = new Info { Size = size };
            if (GetInfo(list[i].Handle, DeviceInfo, ref info, ref size) == uint.MaxValue ||
                info.Vendor != 0x046d || info.Product != 0xc08b || info.Page != 0xff00 || info.Usage != 2) continue;
            var path = Name(list[i].Handle);
            if (path?.StartsWith(Prefix + "01&", StringComparison.OrdinalIgnoreCase) != true) continue;
            if (result != null) return null;
            result = path;
        }
        return result;
    }

    internal static async Task<int> ReadAsync(string path, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(500);
        using var hid = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite,
            bufferSize: 1, FileOptions.Asynchronous);
        var request = new byte[20];
        var reply = new byte[20];
        request[0] = 0x11; // Long report
        request[1] = 0xff; // Corded device
        request[3] = 0x0d; // ROOT.GetFeature, client ID 13
        request[4] = 0x22;
        request[5] = 0x01; // AdjustableDPI
        if (!await Query() || reply[4] is 0 or >= 0xfe) return 0;
        request[2] = reply[4];
        request[3] = 0x2d; // GetSensorDpi, sensor 0
        request[4] = request[5] = 0;
        return await Query() ? ParseDpi(reply) : 0;

        async Task<bool> Query()
        {
            await hid.WriteAsync(request, timeout.Token).ConfigureAwait(false);
            for (int i = 0; i < 16; ++i)
            {
                int n = await hid.ReadAsync(reply, timeout.Token).ConfigureAwait(false);
                if (n != reply.Length) return false;
                if (reply.AsSpan(0, 4).SequenceEqual(request.AsSpan(0, 4))) return true;
            }
            return false;
        }
    }

    internal static int ParseDpi(ReadOnlySpan<byte> reply)
    {
        if (reply.Length != 20 || reply[0] != 0x11 || reply[1] != 0xff || reply[3] != 0x2d || reply[4] != 0)
            return 0;
        int dpi = (reply[5] << 8) | reply[6];
        return dpi is >= 100 and <= 25600 ? dpi : 0;
    }
}

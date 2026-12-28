using System.Diagnostics;
using System.Runtime.InteropServices;
using MorphCursor.App.Interop;
using MorphCursor.App.Services;
using MorphCursor.Core;
using Service = MorphCursor.App.Services.SystemCursorModeService;

// Draw real HCURSORs off-screen. The slot table below is private to the
// test and never calls SetSystemCursor or reloads the interactive scheme.
internal static class CursorRecoveryTests
{
    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(nint process, uint flags);

    internal static void Run()
    {
        var blank = Service.CreateTransparentCursor();
        using var art = new System.Drawing.Bitmap(32, 32);
        art.SetPixel(7, 8, System.Drawing.Color.White);
        art.SetPixel(9, 8, System.Drawing.Color.Black);
        var visible = Service.CreateBitmapCursor(art, 0, 0);
        try
        {
            using var self = Process.GetCurrentProcess();
            var handle = self.Handle;
            using var probe = new Service.CursorImageProbe();
            Check(!probe.HasInk(0) && !probe.HasInk(blank) && probe.HasInk(visible), "cursor pixel detection");
            var before = GetGuiResources(handle, 0);
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            for (int i = 0; i < 4000; ++i)
                Check(probe.HasInk((i & 1) == 0 ? blank : visible) == ((i & 1) != 0), "stale DIB");
            var micros = Stopwatch.GetElapsedTime(start).TotalMicroseconds / 4000;
            var allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
            Check(GetGuiResources(handle, 0) <= before + 1, "probe GDI leak");
            Console.WriteLine($"PASS private cursor DIB: {micros:F2} us/check, {allocated} managed bytes / 4000 checks");

            var watch = new Service.HiddenCursorWatch();
            var image = new Dictionary<nint, nint>();
            var writes = new List<int>();
            int reads = 0;
            nint Load(int id) => id;
            bool Ink(nint h)
            {
                ++reads;
                return probe.HasInk(image.GetValueOrDefault(h, blank));
            }
            void Hide(int id)
            {
                writes.Add(id);
                image[id] = blank;
            }
            var arrow = new CursorSnapshot(50, 50, CursorState.Arrow, true, false, false, NativeMethods.IdcArrow);
            void Tick(long ms, CursorSnapshot sample) => watch.Repair(sample, ms, Load, Ink, Hide);
            Tick(0, arrow);
            Check(reads == 1 && writes.Count == 0, "healthy slot must not rewrite the scheme");
            image[NativeMethods.IdcArrow] = image[NativeMethods.IdcHand] = visible;
            Tick(125, arrow with { IsVisible = false });
            Tick(125, arrow with { Handle = 12345 });
            Tick(125, arrow with { State = CursorState.Unknown });
            Check(reads == 1 && writes.Count == 0, "hidden or custom cursor");
            Tick(125, arrow);
            Check(writes.SequenceEqual(new[] { NativeMethods.IdcArrow, NativeMethods.IdcHand }) &&
                reads == 15, "restore only the changed slots with stable handles and no movement");
            writes.Clear();
            image[NativeMethods.IdcArrow] = visible;
            Tick(225, arrow);
            Check(writes.Count == 0, "rate limit consecutive repairs");
            Tick(625, arrow);
            Tick(1125, arrow);
            Check(writes.SequenceEqual(new[] { NativeMethods.IdcArrow }), "single slot repair then no further writes");
        }
        finally
        {
            NativeMethods.DestroyCursor(visible);
            NativeMethods.DestroyCursor(blank);
        }
        Console.WriteLine("PASS unchanged system handle, restored artwork, private cursor, bounded writes");
    }

    private static void Check(bool pass, string reason)
    {
        if (!pass) throw new InvalidOperationException(reason);
    }
}

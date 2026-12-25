using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using MorphCursor.App.Interop;
using MorphCursor.App.Rendering;
using MorphCursor.App.Services;
using MorphCursor.Core;

// STA rendering with real HCURSORs. Never install them or touch the user's scheme.
internal static class Program
{
    [DllImport("user32.dll")]
    private static extern uint GetGuiResources(nint process, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DrawIconEx(nint hdc, int x, int y, nint icon, int width,
        int height, uint step, nint brush, uint flags);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    private static int _framesChecked;

    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Contains("--test-signing"))
        {
            TestOfflineSigning();
            TestSetupInMemory();
        }
        TestReleaseNotes();
        TestPointerChannel();
        if (args.Contains("--test-transport")) TestTransport();
        var animator = new ShellCursorAnimator();
        var arrow = new CursorSnapshot(0, 0, CursorState.Arrow, true, false, false, 0);
        Check(ShellCursorAnimator.Slot(arrow with { IsVisible = false }) == 0, "invisible");
        Check(ShellCursorAnimator.Slot(arrow with { State = CursorState.Unknown }) == 0, "custom");
        Check(ShellCursorAnimator.Slot(arrow with { State = CursorState.Text }) == 0, "text");
        Check(ShellCursorAnimator.Slot(arrow with { State = CursorState.Link }) == NativeMethods.IdcHand, "link");
        TestRenderedColors(arrow);
        TestShellFinder(arrow, 40);
        TestShellFinder(arrow, 120);
        TestShellFinder(arrow with { State = CursorState.Link }, 120);
        TestShellFinder(arrow, 40, oversized: true);
        using var process = Process.GetCurrentProcess();
        foreach (var style in Enum.GetValues<CursorBaseStyle>())
        foreach (var dpi in new uint[] { 96, 144, 192 })
            Exercise(animator, arrow, new CursorSettings { BaseStyle = style }, dpi);
        foreach (var link in Enum.GetValues<LinkCursorStyle>())
            Exercise(animator, arrow with { State = CursorState.Link }, new CursorSettings { LinkStyle = link }, 120);
        Exercise(animator, arrow, new CursorSettings { CursorSize = 0.5 }, 96);
        Exercise(animator, arrow, new CursorSettings { CursorSize = 3 }, 120);
        Exercise(animator, arrow, new CursorSettings { BaseStyle = CursorBaseStyle.WindowsArrow,
            VelocityStretchStrength = 5, StrokeWidth = 4 }, 144);
        // Varying render-target sizes warms Windows' bitmap caches. Check
        // for handle growth separately under a sustained fixed-size load.
        var steady = new CursorSettings();
        Exercise(animator, arrow, steady, 96);
        var gdi = GetGuiResources(process.Handle, 0);
        var user = GetGuiResources(process.Handle, 1);
        for (var i = 0; i < 15; i++)
            Exercise(animator, arrow, steady, 96);
        var gdiDelta = (int)GetGuiResources(process.Handle, 0) - (int)gdi;
        var userDelta = (int)GetGuiResources(process.Handle, 1) - (int)user;
        Console.WriteLine($"Frames {_framesChecked}, GDI delta {gdiDelta}, USER delta {userDelta}");
        Check(gdiDelta < 8 && userDelta < 8, "native handle growth");
        Console.WriteLine("PASS animation, press, hotspot, native handle cleanup and idle");
    }

    // Run the companion's actual update loop on an isolated, non-input
    // desktop. Build tests/MorphCursor.PointerHostTests/window.cpp first.
    private static void TestTransport()
    {
        using var channel = new PointerChannel();
        var file = System.IO.Path.GetFullPath("artifacts/access/host-window-test.exe");
        using var process = Process.Start(new ProcessStartInfo(file, channel.Id)
        {
            CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden
        })!;
        void WaitFor(Func<bool> predicate)
        {
            for (var i = 0; i < 100; i++)
            {
                if (predicate()) return;
                Check(!process.HasExited, "host process exited");
                System.Threading.Thread.Sleep(8);
            }
            throw new TimeoutException("No reply from isolated pointer host.");
        }
        WaitFor(() => channel.Pulse() && channel.Window != 0);
        using var image = new Bitmap(64, 64, PixelFormat.Format32bppPArgb);
        image.SetPixel(24, 24, Color.Gold);
        for (var i = 0; i < 50; i++)
        {
            channel.Present(NativeMethods.IdcArrow, image, 24);
            WaitFor(() => channel.Presented);
            channel.Hide();
            channel.Pulse();
        }
        channel.Disconnect();
        Check(process.WaitForExit(2000) && process.ExitCode == 0, "clean shutdown");
        Console.WriteLine("PASS 50 isolated cross-process show/hide cycles and disconnect");
    }

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern nint CertOpenStore(nint type, uint encoding, nint provider, uint flags, nint parameter);

    [DllImport("crypt32.dll")]
    private static extern bool CertCloseStore(nint store, uint flags);

    private static void TestSetupInMemory()
    {
        var handle = CertOpenStore(2, 0, 0, 0x2000, 0); // CERT_STORE_PROV_MEMORY
        Check(handle != 0, "memory store");
        using var store = new X509Store(handle);
        CertCloseStore(handle, 0);
        var folder = System.IO.Directory.CreateTempSubdirectory("MorphCursor.TransactionTest.");
        var dir = folder.FullName;
        var other = System.IO.Path.Combine(dir, "other.exe");
        var image = System.IO.Path.Combine(dir, "MorphCursor.PointerHost.exe");
        var receipt = System.IO.Path.Combine(dir, LocalPointerSetup.Receipt);
        try
        {
            using var sibling = new X509Certificate2(PointerSigning.CreateDisplayCopy(other));
            store.Add(sibling);
            try { LocalPointerSetup.InstallFiles(dir, store, _ => false); }
            catch (System.Security.Cryptography.CryptographicException) { }
            Check(!System.IO.File.Exists(receipt) && !System.IO.File.Exists(image) &&
                store.Certificates.Count == 1, "rollback");
            LocalPointerSetup.InstallFiles(dir, store, _ => true);
            Check(System.IO.File.Exists(receipt) && System.IO.File.Exists(image) &&
                store.Certificates.Count == 2, "memory enrollment");
            var copy = System.IO.File.ReadAllBytes(image);
            System.IO.File.AppendAllText(image, "replaced");
            try { LocalPointerSetup.RemoveFiles(dir, store); }
            catch (System.IO.IOException) { }
            Check(System.IO.File.Exists(image) && store.Certificates.Count == 2, "unexpected component preserved");
            System.IO.File.WriteAllBytes(image, copy);
            LocalPointerSetup.RemoveFiles(dir, store);
            Check(store.Certificates.Count == 1 && sibling.Equals(store.Certificates[0]) &&
                !System.IO.File.Exists(image) && !System.IO.File.Exists(receipt), "exact removal");
            Console.WriteLine("PASS in-memory install, trust failure rollback, changed file refused, same-subject certificate preserved");
        }
        finally
        {
            System.IO.File.Delete(other);
            System.IO.File.Delete(receipt);
            System.IO.File.Delete(image);
            folder.Delete();
        }
    }

    private static void TestOfflineSigning()
    {
        Check(PointerSigning.Available, "missing embedded pointer host");
        var directory = System.IO.Directory.CreateTempSubdirectory("MorphCursor.SigningTest.");
        var file = System.IO.Path.Combine(directory.FullName, "PointerTest.exe");
        try
        {
            var raw = PointerSigning.CreateDisplayCopy(file);
            using var cert = new System.Security.Cryptography.X509Certificates.X509Certificate2(raw);
            Check(!cert.HasPrivateKey && cert.Subject == PointerSigning.Subject, "certificate identity");
            var status = PointerHost.TrustStatus(file);
            Check(status == unchecked((int)0x800B0109), $"expected an untrusted root, got 0x{status:X8}");
            CheckThrowsExisting(file);
            Console.WriteLine("PASS embedded pointer signed, private key absent, certificate not trusted, overwrite rejected");
        }
        finally
        {
            System.IO.File.Delete(file);
            directory.Delete();
        }

        static void CheckThrowsExisting(string name)
        {
            try { PointerSigning.CreateDisplayCopy(name); }
            catch (System.IO.IOException) { return; }
            throw new Exception("overwrote existing file");
        }
    }

    private static void TestPointerChannel()
    {
        using var channel = new PointerChannel();
        using var peer = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(channel.Name);
        using var memory = peer.CreateViewAccessor(0, PointerChannel.Capacity);
        Check(memory.ReadInt32(0) == PointerChannel.Magic && memory.ReadInt32(4) == Environment.ProcessId,
            "host header");
        Check(!channel.Pulse() && !channel.Presented, "missing UIAccess helper");
        memory.Write(40, PointerChannel.Now);
        memory.Write(24, 1);
        Check(channel.Pulse(), "ready heartbeat");
        using var sample = new Bitmap(64, 64, PixelFormat.Format32bppPArgb);
        sample.SetPixel(24, 24, Color.Gold);
        channel.Present(NativeMethods.IdcArrow, sample, 24);
        Check(memory.ReadInt32(8) == 2 && memory.ReadInt32(12) == 64 && memory.ReadInt32(16) == 24 &&
              memory.ReadInt32(64 + (24 * 64 + 24) * 4) == Color.Gold.ToArgb(), "pixel transport");
        var epoch = memory.ReadInt32(20);
        Check(!channel.Presented, "no hiding until acknowledgement");
        memory.Write(28, epoch);
        Check(channel.Presented && !channel.Rejected, "visible acknowledgement");
        channel.Hide();
        Check(memory.ReadInt32(12) == 0 && !channel.Presented, "stop display");
        channel.Present(NativeMethods.IdcHand, sample, 24);
        Check(!channel.Presented && epoch != memory.ReadInt32(20), "old acknowledgement rejected");
        memory.Write(28, -memory.ReadInt32(20));
        Check(!channel.Presented && channel.Rejected, "occluded");
        memory.Write(40, PointerChannel.Now - 900);
        Check(!channel.Pulse(), "hung host");
        Check(!PointerHost.IsTrusted(typeof(Program).Assembly.Location), "unsigned executable");
        Console.WriteLine("PASS UIAccess channel, visibility handshake, occlusion, stale host, unsigned file");
    }

    private static void TestReleaseNotes()
    {
        var highlights = ReleaseNotes.Read();
        Check(highlights.Count > 0 && highlights.All(item =>
            !string.IsNullOrWhiteSpace(item.Title) && !string.IsNullOrWhiteSpace(item.Detail)),
            "missing embedded highlights for this build");
        const string sample = "## Title\r\n### 本版更新\r\n- **变化** 描述\r\n- **broken\r\n### Next\n- **other** ignored";
        Check(ReleaseNotes.Parse(sample).Single() == new ReleaseHighlight("变化", "描述"), "notes section");
        Check(ReleaseNotes.Parse("no highlights").Count == 0, "notes fallback");
        foreach (bool updated in new[] { false, true })
        {
            var window = new MorphCursor.App.ReleaseNotesWindow(updated);
            Check(window.Heading.Text.Contains(GitHubUpdates.Current) &&
                window.Heading.Text.StartsWith("已更新至") == updated &&
                window.Highlights.Items.Count == highlights.Count, "installed vs manual notes");
            window.Close();
        }
        Console.WriteLine($"PASS {highlights.Count} embedded release highlights and both popup states");
    }

    private static void TestRenderedColors(CursorSnapshot arrow)
    {
        var animator = new ShellCursorAnimator();
        var checkedImages = 0;
        foreach (var mode in Enum.GetValues<CursorColorMode>())
        foreach (var state in new[] { CursorState.Arrow, CursorState.Link })
        {
            var settings = new CursorSettings
            {
                BaseStyle = CursorBaseStyle.CutArrow, LinkStyle = LinkCursorStyle.Hand,
                AccentColor = "#0F87D8", OutlineColor = "#ED4C23", ColorMode = mode
            };
            var expected = CursorColors.Resolve(settings);
            var fill = ColorTranslator.FromHtml(expected.Fill).ToArgb();
            var outline = ColorTranslator.FromHtml(expected.Outline).ToArgb();
            animator.Step(arrow with { State = state }, settings, 192, 0, 1f / 120,
                (_, image, _) =>
                {
                    var pixels = new int[image.Width * image.Height];
                    var data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height),
                        ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
                    finally { image.UnlockBits(data); }
                    Check(pixels.Contains(fill) && pixels.Contains(outline), $"rendered {state} {mode}");
                    checkedImages++;
                });
        }
        Check(checkedImages == 10, "palette changes must invalidate the rendered cursor");
        Console.WriteLine("PASS 10 rendered arrow and link palettes, independent fill and outline");
    }

    private static void TestShellFinder(CursorSnapshot snapshot, int rate, bool oversized = false)
    {
        const uint dpi = 144;
        const int press = 238;
        var settings = new CursorSettings
        {
            CursorSize = oversized ? 1.55 : .740408163265306,
            BaseStyle = oversized ? CursorBaseStyle.WindowsArrow : CursorBaseStyle.CutArrow,
            VelocityStretchStrength = oversized ? 5 : 1, FinderEnabled = true, FinderZoom = 7,
            FinderStars = true, FinderElasticity = 2
        };
        var finder = new PointerFinder();
        var animator = new ShellCursorAnimator();
        using var channel = new PointerChannel();
        var i = 0;
        var peak = 0;
        var initial = 0;
        var last = 0;
        var retracts = 0;
        var stars = false;
        var jelly = false;
        var active = false;
        var moving = false;
        void Present(int id, Bitmap image, int hotspot)
        {
            last = i;
            var size = image.Width;
            Check(id == ShellCursorAnimator.Slot(snapshot), "finder slot");
            Check(size == (finder.Frame.Active ? PointerChannel.MaxSide :
                ShellCursorAnimator.FrameSize(settings, dpi)), "finder bitmap size");
            if (rate == 120) channel.Present(id, image, hotspot);
            else
            {
                var cursor = SystemCursorModeService.CreateBitmapCursor(image, hotspot, hotspot);
                try
                {
                    Check(NativeMethods.GetIconInfo(cursor, out var info), "finder GetIconInfo");
                    try { Check(info.HotspotX == hotspot && info.HotspotY == hotspot, "finder hotspot"); }
                    finally
                    {
                        NativeMethods.DeleteObject(info.ColorBitmap);
                        NativeMethods.DeleteObject(info.MaskBitmap);
                    }
                }
                finally { NativeMethods.DestroyCursor(cursor); }
            }
            var pixels = new int[size * size];
            var data = image.LockBits(new Rectangle(0, 0, size, size),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
            finally { image.UnlockBits(data); }
            int area = pixels.Count(p => p < 0);
            Check(area > 0, "empty finder");
            for (int x = 0; x < size; x++)
                Check(pixels[x] == 0 && pixels[^(x+1)] == 0 && pixels[x*size] == 0 &&
                    pixels[(x+1)*size-1] == 0, $"finder clipping {snapshot.State} {i} {size}");
            if (initial == 0) initial = area;
            if (!finder.Frame.Active) return;
            peak = Math.Max(peak, area);
            if (finder.Frame.Retracting) retracts++;
            if (finder.Frame.EmitStars && pixels.Any(p => (uint)p >> 24 > 160 &&
                ((p >> 16) & 255) - (p & 255) > 80)) stars = true;
            jelly |= finder.Frame.Jelly != default;
        }

        // Start moving on the desktop. Start the native renderer partway
        // through, cross another boundary mid-gesture, then click and rest.
        for (; i < 500; i++)
        {
            var x = 800 + 1.5 * 185 * Math.Sin(2 * Math.PI * 5 * Math.Min(i, press) / 144);
            var frame = finder.Step(new((float)x, 540), 1d / 144, 1.5, settings, pressed: i == press);
            if (i < 32) continue;
            if (i == 163) animator.Reset();
            if (i == 164) Check(frame.Active && frame.Scale > 3, "lost finder on renderer change");
            active |= frame.Scale >= 6.9;
            moving = animator.Step(snapshot with { ScreenX = x, ScreenY = 540, IsLeftButtonDown = i == press },
                settings, dpi, i * Stopwatch.Frequency / 144, 1f / 144, Present, rate, frame);
        }
        Check(active && jelly && peak > 4 * initial, $"no enlargement {initial} {peak}");
        Check(stars, "no rendered stars");
        Check(retracts >= 4 && !moving && !finder.Frame.Active && last < 465, "click return and idle");
        Console.WriteLine($"PASS menu finder {snapshot.State} {rate} Hz {settings.CursorSize:F2}x, " +
            $"pixels {initial} to {peak}, stars, jelly, {retracts} click frames and idle");
    }

    private static void Exercise(ShellCursorAnimator animator, CursorSnapshot start, CursorSettings settings, uint dpi)
    {
        animator.Reset();
        var frame = 0;
        var hashes = new HashSet<int>();
        var lastFrame = -100;
        var first = 0;
        var latest = 0;
        var pressed = 0;
        var frames = 0;
        void Present(int id, Bitmap bitmap, int hotspot)
        {
            Check(id == ShellCursorAnimator.Slot(start), "wrong slot");
            Check(bitmap.Width == ShellCursorAnimator.FrameSize(settings, dpi), "DPI");
            Check(frame - lastFrame >= 3, "40 Hz cap");
            lastFrame = frame;
            var cursor = SystemCursorModeService.CreateBitmapCursor(bitmap, hotspot, hotspot);
            try
            {
                if (frame == 0)
                {
                    using var actual = new Bitmap(bitmap.Width, bitmap.Height);
                    using var graphics = Graphics.FromImage(actual);
                    graphics.Clear(Color.Black);
                    var dc = graphics.GetHdc();
                    try { Check(DrawIconEx(dc, 0, 0, cursor, bitmap.Width, bitmap.Height, 0, 0, 3), "DrawIconEx"); }
                    finally { graphics.ReleaseHdc(dc); }
                    Check(actual.GetPixel(0, 0).ToArgb() == Color.Black.ToArgb(), "native transparency");
                    Check(Enumerable.Range(0, bitmap.Width).Any(x =>
                        Enumerable.Range(0, bitmap.Height).Any(y => actual.GetPixel(x, y).G > 80)), "native image");
                }
                Check(NativeMethods.GetIconInfo(cursor, out var info), "GetIconInfo");
                try
                {
                    Check(!info.IsIcon && info.HotspotX == hotspot && info.HotspotY == hotspot, "fixed hotspot");
                    Check(info.ColorBitmap != 0 && info.MaskBitmap != 0, "color and mask");
                }
                finally
                {
                    NativeMethods.DeleteObject(info.ColorBitmap);
                    NativeMethods.DeleteObject(info.MaskBitmap);
                }
            }
            finally
            {
                Check(NativeMethods.DestroyCursor(cursor), "destroy HCURSOR");
            }

            var pixels = new int[bitmap.Width * bitmap.Height];
            var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try { Marshal.Copy(data.Scan0, pixels, 0, pixels.Length); }
            finally { bitmap.UnlockBits(data); }
            Check(pixels.Any(p => p < 0), "empty cursor");
            for (var edge = 0; edge < bitmap.Width; edge++)
            {
                Check(pixels[edge] == 0 && pixels[^(edge + 1)] == 0 &&
                    pixels[edge * bitmap.Width] == 0 && pixels[(edge + 1) * bitmap.Width - 1] == 0, "clipping");
            }
            var hash = new HashCode();
            hash.AddBytes(MemoryMarshal.AsBytes(pixels.AsSpan()));
            latest = hash.ToHashCode();
            if (frame == 0) first = latest;
            if (frame is > 150 and < 195) pressed = latest;
            hashes.Add(latest);
            frames++;
            _framesChecked++;
        }
        bool moving = false;
        for (; frame < 480; frame++)
        {
            var s = start with
            {
                ScreenX = Math.Min(60, frame) * 9,
                ScreenY = -Math.Min(60, frame) * 18,
                IsLeftButtonDown = frame is >= 140 and < 200
            };
            moving = animator.Step(s, settings, dpi, frame * Stopwatch.Frequency / 120, 1f / 120, Present);
        }
        Check(!moving && lastFrame < 400, "idle writes");
        Check(hashes.Count > 5 && pressed != first && pressed != 0, "no motion or click");
        Check(first == latest, $"did not return to rest {settings.BaseStyle} {start.State} {dpi}");
        Console.WriteLine($"PASS {settings.BaseStyle} {start.State} {settings.LinkStyle} {dpi}dpi {settings.CursorSize}x {frames} frames");
    }
}

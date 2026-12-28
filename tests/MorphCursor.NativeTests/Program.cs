using System.Diagnostics;
using System.Security.Cryptography.X509Certificates;
using System.Drawing;
using System.Windows.Media.Imaging;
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

    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] private static extern nint CreateBitmap(int width, int height, uint planes, uint depth, nint bits);
    [DllImport("gdi32.dll")] private static extern int DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(nint dc, int x, int y);
    [DllImport("gdi32.dll")] private static extern uint SetPixel(nint dc, int x, int y, uint color);

    private static void TestTransparency()
    {
        var pixels = new int[64 * 64];
        pixels[6 * 64 + 10] = unchecked((int)0x80804020);
        pixels[7 * 64 + 10] = unchecked((int)0xffff8040);
        var image = BitmapSource.Create(64, 64, 96, 96, System.Windows.Media.PixelFormats.Pbgra32,
            null, pixels, 64 * 4);
        using var frames = new SystemCursorModeService.NativeFrameBuffer();
        var cursor = frames.CreateCursor(image, 10);
        var dc = CreateCompatibleDC(0);
        var bitmap = CreateBitmap(64, 64, 1, 32, 0);
        var old = SelectObject(dc, bitmap);
        try
        {
            // Reuse the bitmaps, resize them for a finder frame, then drop
            // both. The already issued cursor must retain its original pixels.
            foreach (var side in new[] { 64, PointerChannel.MaxSide, 64 })
            {
                var next = BitmapSource.Create(side, side, 96, 96, System.Windows.Media.PixelFormats.Pbgra32,
                    null, new int[side * side], side * 4);
                Check(NativeMethods.DestroyCursor(frames.CreateCursor(next, side / 2)), "reuse/resize");
            }
            frames.Clear();
            for (int y = 5; y < 8; y++) SetPixel(dc, 10, y, 0xffffff);
            Check(DrawIconEx(dc, 0, 0, cursor, 64, 64, 0, 0, 3), "draw alpha sample");
            Check(GetPixel(dc, 10, 5) == 0xffffff && GetPixel(dc, 10, 7) == 0x4080ff, "top-down color and transparency");
            var result = GetPixel(dc, 10, 6);
            Check(Math.Abs((int)(result & 255) - 255) <= 1 &&
                Math.Abs((int)((result >> 8) & 255) - 191) <= 1 &&
                Math.Abs((int)((result >> 16) & 255) - 159) <= 1, $"double alpha {result:x}");
            Console.WriteLine("PASS native half-opacity color on white, top-down orientation and transparency");
        }
        finally
        {
            SelectObject(dc, old);
            NativeMethods.DeleteObject(bitmap);
            DeleteDC(dc);
            NativeMethods.DestroyCursor(cursor);
        }
    }

    private static BitmapSource Sample()
    {
        var pixels = new int[64 * 64];
        pixels[24 * 64 + 24] = Color.Gold.ToArgb();
        return BitmapSource.Create(64, 64, 96, 96, System.Windows.Media.PixelFormats.Pbgra32,
            null, pixels, 64 * 4);
    }

    private static void TestResizeSwitch()
    {
        var surface = new CursorSurface();
        surface.Configure(new CursorSettings { TransitionSpeed = 8 });
        var point = new System.Windows.Point(64, 64);
        surface.UpdateCursor(point, CursorState.Arrow, false, false, false,
            1d / 144, default, 0, 0);
        surface.UpdateCursor(point, CursorState.ResizeVertical, false, false, false,
            1d / 144, default, 0, 0);
        Check(surface.CurrentState == CursorState.ResizeVertical &&
            surface.TransitionProgress >= 1, "resize pointer must switch without transition delay");
        surface.UpdateCursor(point, CursorState.Arrow, false, false, false,
            1d / 144, default, 0, 0);
        Check(surface.CurrentState == CursorState.Arrow && surface.TransitionProgress >= 1,
            "arrow must return immediately after resize pointer");
        Console.WriteLine("PASS Excel-style resize pointer switches immediately");
    }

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
        StartupTests.Run();
        TestReleaseNotes();
        PersistentThemeTests.Run();
        CursorRecoveryTests.Run();
        TestThemeSettings();
        ShellPerfTests.Run();
        SurfaceFeedbackTests.Run();
        InputSettingsUiTests.Run();
        KeyStatisticsUiTests.Run();
        UiAccessTransitionTests.Run();
        TestPointerChannel();
        if (args.Contains("--test-transport")) TestTransport();
        var animator = new ShellCursorAnimator();
        var arrow = new CursorSnapshot(0, 0, CursorState.Arrow, true, false, false, 0);
        Check(ShellCursorAnimator.Slot(arrow with { IsVisible = false }) == 0, "invisible");
        Check(ShellCursorAnimator.Slot(arrow with { State = CursorState.Unknown }) == 0, "custom");
        Check(ShellCursorAnimator.Slot(arrow with { State = CursorState.Text }) == 0, "text");
        Check(ShellCursorAnimator.Slot(arrow with { State = CursorState.Link }) == NativeMethods.IdcHand, "link");
        Check(ShellCursorAnimator.Slot(arrow with { State = CursorState.AppStarting }) == NativeMethods.IdcAppStarting, "app starting");
        TestTransparency();
        TestResizeSwitch();
        TestRenderedColors(arrow);
        TestSteadyMotion(arrow);
        TestOverlayBounds();
        TestShellFinder(arrow, 72);
        TestShellFinder(arrow, 144);
        TestShellFinder(arrow with { State = CursorState.Link }, 144);
        TestShellFinder(arrow, 72, oversized: true);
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
        var image = Sample();
        using var observer = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting(channel.Name);
        using var memory = observer.CreateViewAccessor(0, PointerChannel.Capacity);
        var elapsed = new double[50];
        for (var i = 0; i < elapsed.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            channel.Present(NativeMethods.IdcArrow, image, 24);
            WaitFor(() => channel.Presented);
            elapsed[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            channel.Hide();
            WaitFor(() => memory.ReadInt32(28) == 0);
            channel.Pulse();
        }
        Array.Sort(elapsed);
        Console.WriteLine($"Isolated host acknowledgement with 8ms polling, p95 {elapsed[47]:F2}ms, max {elapsed[^1]:F2}ms");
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
        var sample = Sample();
        channel.Present(NativeMethods.IdcArrow, sample, 24);
        Check(memory.ReadInt32(8) == 2 && memory.ReadInt32(12) == 64 && memory.ReadInt32(16) == 24 &&
              memory.ReadInt32(64 + (24 * 64 + 24) * 4) == Color.Gold.ToArgb(), "pixel transport");
        channel.UpdatePosition();
        Check(memory.ReadInt32(8) == 2, "position without pixel transfer");
        foreach (var bad in new[] { BitmapSource.Create(257, 257, 96, 96, System.Windows.Media.PixelFormats.Pbgra32,
                    null, new int[257 * 257], 257 * 4),
                BitmapSource.Create(64, 64, 96, 96, System.Windows.Media.PixelFormats.Bgra32,
                    null, new int[64 * 64], 64 * 4) })
        {
            try { channel.Present(0, bad, 24); throw new Exception("invalid frame accepted"); }
            catch (ArgumentException) { }
            Check(memory.ReadInt32(8) == 2, "invalid image must not enter mailbox");
        }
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

    private static void TestThemeSettings()
    {
        var window = new MorphCursor.App.SettingsWindow(new CursorSettings(), "settings.json",
            false, _ => false, PresetCatalog.Create, _ => { });
        try
        {
            window.ShowUpdatePage();
            Check(window.SystemTab.IsChecked == true && !window.ThemeDetails.IsExpanded,
                "update shortcut leaves theme actions closed");
            window.ThemeDetails.IsExpanded = true;
            window.SystemCursorThemeStatus.Text = "已安装静态指针，退出后仍生效。更换配色或大小后，可点下方按钮更新。";
            var layout = (System.Windows.FrameworkElement)window.Content;
            foreach (var width in new[] { window.MinWidth, 1016d })
            {
                var size = new System.Windows.Size(width, 640);
                layout.Measure(size);
                layout.Arrange(new System.Windows.Rect(size));
                layout.UpdateLayout();
                var install = window.InstallSystemCursorButton;
                var restore = window.RestoreSystemCursorButton;
                var right = restore.TranslatePoint(new System.Windows.Point(restore.ActualWidth, 0), layout);
                Check(install.ActualWidth > 80 && restore.ActualWidth > 100 && right.X <= width &&
                    !restore.IsEnabled && install.IsEnabled, "static theme controls must fit the settings page");
            }
        }
        finally { window.Close(); }
        Console.WriteLine("PASS offscreen system cursor settings at minimum and default width");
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
                    var pixels = new int[image.PixelWidth * image.PixelHeight];
                    image.CopyPixels(pixels, image.PixelWidth * 4, 0);
                    Check(pixels.Contains(fill) && pixels.Contains(outline), $"rendered {state} {mode}");
                    checkedImages++;
                });
        }
        Check(checkedImages == 10, "palette changes must invalidate the rendered cursor");
        Console.WriteLine("PASS 10 rendered arrow and link palettes, independent fill and outline");
    }

    private static void TestSteadyMotion(CursorSnapshot arrow)
    {
        var animator = new ShellCursorAnimator();
        var settings = new CursorSettings { VelocityStretchStrength = 0 };
        var draws = 0;
        for (int i = 0; i < 280; i++)
        {
            var snap = arrow with { ScreenX = i * 5, IsLeftButtonDown = i is >= 120 and < 130 };
            animator.Step(snap, settings, 144, i * Stopwatch.Frequency / 144, 1f / 144,
                (_, _, _) => draws++, viaHelper: true);
            if (i is > 0 and < 120)
                Check(draws == 1 && animator.PositionOnly, "motion must still update host position");
            if (i == 120) Check(draws == 2 && !animator.PositionOnly, "press after cached motion");
        }
        Check(draws > 4 && draws < 150 && animator.PositionOnly, "release and cache");
        animator.Reset();
        animator.Step(arrow, settings, 144, 0, 1f / 144, (_, _, _) => draws = -1, viaHelper: true);
        Check(draws == -1 && !animator.PositionOnly, "first image after re-entry");
        Console.WriteLine("PASS constant motion, position wake, click, release and re-entry");
    }

    private static void TestOverlayBounds()
    {
        var drawing = new System.Windows.Media.DrawingGroup();
        int poses = 0;
        foreach (var style in Enum.GetValues<CursorBaseStyle>())
        foreach (var strength in new[] { .32, 1.5, 5 })
        foreach (var size in new[] { .5, .74, 1, 1.5, 2.0, 3 })
        {
            var settings = new CursorSettings { CursorSize = size, VelocityStretchStrength = strength,
                BaseStyle = style, StrokeWidth = 4, GlowStrength = 2, LinkStyle = LinkCursorStyle.Hand };
            var anchor = MorphCursor.App.OverlayWindow.NormalAnchor(settings);
            var surface = new CursorSurface();
            surface.Configure(settings);
            foreach (var state in Enum.GetValues<CursorState>())
            {
                surface.ResetNativeFrame(state);
                for (int i = 0; i < 24; i++)
                {
                    var v = new System.Numerics.Vector2(i < 12 ? -6500 : 6500, i % 12 < 6 ? -6500 : 6500);
                    surface.SetFeedback(i % 3 == 0 ? 0 : i % 3 == 1 ? -1 : 1, default);
                    surface.UpdateCursor(new System.Windows.Point(anchor, anchor), state, i < 6,
                        i is >= 8 and < 12, i is >= 16 and < 19, 1d / 30, v, 0, 0);
                    using (var dc = drawing.Open()) surface.RenderContent(dc);
                    var b = drawing.Bounds;
                    Check(b.Left >= 1 && b.Top >= 1 && b.Right <= 2 * anchor - 1 && b.Bottom <= 2 * anchor - 1,
                        $"overlay clipping {style} {state} {strength} {size} {anchor} {b}");
                    poses++;
                }
            }
        }
        Console.WriteLine($"PASS compact overlay bounds, {poses} poses");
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
        using var buffer = new SystemCursorModeService.NativeFrameBuffer();
        var i = 0;
        var peak = 0;
        var initial = 0;
        var last = 0;
        var retracts = 0;
        var stars = false;
        var jelly = false;
        var active = false;
        var moving = false;
        void Present(int id, BitmapSource image, int hotspot)
        {
            last = i;
            var size = image.PixelWidth;
            Check(id == ShellCursorAnimator.Slot(snapshot), "finder slot");
            Check(size == (finder.Frame.Active ? PointerChannel.MaxSide :
                ShellCursorAnimator.FrameSize(settings, dpi)), "finder bitmap size");
            if (rate == 144) channel.Present(id, image, hotspot);
            else
            {
                var cursor = buffer.CreateCursor(image, hotspot);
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
            image.CopyPixels(pixels, image.PixelWidth * 4, 0);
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
                settings, dpi, i * Stopwatch.Frequency / 144, 1f / 144, Present, frame, viaHelper: rate == 144);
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
        settings = settings with { RefreshRate = 120 };
        var lastFrame = -100;
        var first = 0;
        var latest = 0;
        var pressed = 0;
        var frames = 0;
        using var buffer = new SystemCursorModeService.NativeFrameBuffer();
        void Present(int id, BitmapSource bitmap, int hotspot)
        {
            Check(id == ShellCursorAnimator.Slot(start), "wrong slot");
            Check(bitmap.PixelWidth == ShellCursorAnimator.FrameSize(settings, dpi), "DPI");
            Check(frame - lastFrame >= 2, "native write spacing");
            lastFrame = frame;
            var cursor = buffer.CreateCursor(bitmap, hotspot);
            try
            {
                if (frame == 0)
                {
                    using var actual = new Bitmap(bitmap.PixelWidth, bitmap.PixelHeight);
                    using var graphics = Graphics.FromImage(actual);
                    graphics.Clear(Color.MidnightBlue);
                    var dc = graphics.GetHdc();
                    try { Check(DrawIconEx(dc, 0, 0, cursor, bitmap.PixelWidth, bitmap.PixelHeight, 0, 0, 3), "DrawIconEx"); }
                    finally { graphics.ReleaseHdc(dc); }
                    Check(actual.GetPixel(0, 0).ToArgb() == Color.MidnightBlue.ToArgb(), "native transparency");
                    var source = new int[bitmap.PixelWidth * bitmap.PixelHeight];
                    bitmap.CopyPixels(source, bitmap.PixelWidth * 4, 0);
                    int index = Array.FindIndex(source, p => (uint)p >> 24 >= 250);
                    Check(index >= 0, "opaque pixel");
                    var sample = actual.GetPixel(index % bitmap.PixelWidth, index / bitmap.PixelWidth);
                    var channel = Color.FromArgb(source[index]);
                    Check(Math.Abs(sample.G - channel.G - Color.MidnightBlue.G * (255 - channel.A) / 255) <= 2,
                        $"top-down native image and premultiplied alpha {settings.BaseStyle} {dpi} {index} src {channel} actual {sample}");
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

            var pixels = new int[bitmap.PixelWidth * bitmap.PixelHeight];
            bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            Check(pixels.Any(p => p < 0), "empty cursor");
            for (var edge = 0; edge < bitmap.PixelWidth; edge++)
            {
                Check(pixels[edge] == 0 && pixels[^(edge + 1)] == 0 &&
                    pixels[edge * bitmap.PixelWidth] == 0 && pixels[(edge + 1) * bitmap.PixelWidth - 1] == 0, "clipping");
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

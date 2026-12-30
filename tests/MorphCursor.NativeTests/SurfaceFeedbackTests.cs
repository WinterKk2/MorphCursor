using System.Diagnostics;
using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.App.Rendering;
using MorphCursor.Core;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

// All rendering is off-screen. No hooks, native cursor changes or input events.
internal static class SurfaceFeedbackTests
{
    private static readonly Point Center = new(96, 96);
    private static readonly CursorSettings Settings = new()
    {
        CursorSize = .85, BaseStyle = CursorBaseStyle.CutArrow, TransitionSpeed = 10,
        ShapeSizes = new CursorSizes { Arrow = .6, Link = 1.8, Text = 1.2, ResizeVertical = 2 }
    };

    internal static void Run()
    {
        SizeTransitions();
        KeycapBounds();
        StationaryKeycap();
        CrossSurfaceLabels();
        StationaryBurst();
        KeyboardFrames();
        MiddleClickAtLargeSystemSize();
        foreach (var state in Enum.GetValues<CursorState>())
        {
            var surface = Create(Settings, state);
            var uniform = Create(Settings with
            {
                CursorSize = Settings.SizeFor(state), ShapeSizes = CursorSizes.Empty
            }, state);
            Check(Pixels(surface).SequenceEqual(Pixels(uniform)), $"shape scale {state}");
            if (state is not (CursorState.Link or CursorState.Arrow)) continue;
            var finder = new FinderFrame(2, default, true);
            foreach (var cursor in new[] { surface, uniform })
            {
                cursor.SetFinder(finder);
                Step(cursor, state);
            }
            Check(Pixels(surface).SequenceEqual(Pixels(uniform)), $"finder scale {state}");
        }

        foreach (var state in new[] { CursorState.Arrow, CursorState.Text, CursorState.Link })
            Feedback(state);
        foreach (var helper in new[] { false, true }) ShellFeedback(helper);
        Console.WriteLine("PASS per-shape sizes, interrupted transitions, finder, wheel, key and final resting frames");
    }

    private static void CrossSurfaceLabels()
    {
        var settings = Settings with { KeyPulseEnabled = true, KeycapSize = .75, ShowKeyLetters = true };
        var input = new InputFeedback();
        var source = new KeyOrigin(new Vector2(400, 500), 1);
        input.Tap((byte)'A', source: source, size: settings.KeycapSize);
        input.Step(.16);
        var first = input.Keycap;
        input.Tap(0x5b, source: source, size: settings.KeycapSize);
        input.Step(.04);
        var frame = input.Keycap;
        var sample = new CursorSnapshot(400, 500, CursorState.Arrow, true, false, false, 0);
        var region = ShellCursorAnimator.KeyViewport(sample, settings, 96);
        var far = ShellCursorAnimator.KeyViewport(sample with { ScreenX = -1400 }, settings, 144);
        Check(frame.Caps!.Items.Length == 2 && frame.Caps.Items[0].Age > first.Age &&
            frame.Caps.Items[0].Label == "A" && frame.Label == "Win" &&
            region.Owns(first, settings.KeycapSize) && !far.Owns(first, settings.KeycapSize) &&
            !default(KeyboardViewport).Owns(first, settings.KeycapSize), "menu retains desktop origins once");

        int[] Render(KeycapFrame key, bool helper, bool show)
        {
            int[]? pixels = null;
            var renderer = new ShellCursorAnimator();
            renderer.Step(sample with { Keycap = key }, settings with { ShowKeyLetters = show }, 96,
                1, 1f / 60, (_, image, _) =>
                {
                    pixels = new int[image.PixelWidth * image.PixelHeight];
                    image.CopyPixels(pixels, image.PixelWidth * 4, 0);
                }, viaHelper: helper);
            return pixels ?? throw new InvalidOperationException("no frame");
        }

        foreach (bool helper in new[] { false, true })
        {
            var plain = Render(default, helper, true);
            var onlyA = first.Caps!.Items[0];
            var blank = onlyA with { Code = KeycapFrame.Mask };
            Check(!Render(onlyA, helper, true).SequenceEqual(Render(blank, helper, true)) &&
                !Render(frame, helper, true).SequenceEqual(plain) &&
                Render(frame, helper, false).SequenceEqual(plain), "letter pixels survive native/assistant handoff");
            var burst = new InputFeedback();
            burst.Tap((byte)'M', KeyboardEffect.KeyGlyph, source);
            burst.Step(.12);
            Check(!Render(burst.Keycap, helper, true).SequenceEqual(plain) &&
                Render(burst.Keycap, helper, false).SequenceEqual(plain), "scatter survives handoff");
        }
        input.Step(.30);
        Check(input.Keycap.Label == "Win" && input.Keycap.Caps?.Items.Length == 1, "independent expiry");
        input.Step(.15);
        Check(!input.Active, "Win key expires once");
        Console.WriteLine("PASS desktop to Start, native and UIAccess keycap/glyph pixels, masking and expiry");
    }

    private static void StationaryKeycap()
    {
        var feedback = new InputFeedback();
        var origin = new KeyOrigin(new Vector2(600, 400), 1);
        feedback.Tap(0x20, KeyboardEffect.Keycap, origin, new KeycapBounds(0, 400, 600, 1000), 2);
        feedback.Step(.13);
        var art = new KeycapRenderer();
        Rect Bounds(KeyboardViewport viewport)
        {
            var group = new DrawingGroup();
            using (var dc = group.Open())
                art.DrawLocated(dc, feedback.Keycap, viewport, 2, Colors.Gold);
            var b = group.Bounds;
            return new Rect(b.X * viewport.PixelsPerDip + viewport.Left, b.Y * viewport.PixelsPerDip + viewport.Top,
                b.Width * viewport.PixelsPerDip, b.Height * viewport.PixelsPerDip);
        }
        var old = Bounds(new KeyboardViewport(400, 200, 1));
        feedback.Step(.1);
        var moved = Bounds(new KeyboardViewport(-680, -125, 1.5));
        Check(old.Right < 600 && old.Top > 400 && (old.TopLeft - moved.TopLeft).Length < .001 &&
            (old.BottomRight - moved.BottomRight).Length < .001, "frozen keycap edge and position");
        var next = new KeyOrigin(new(-300, 200), 1, Native: true);
        feedback.Tap(0x0d, KeyboardEffect.Keycap, next);
        feedback.Step(.15);
        Check(feedback.Keycap.Caps?.Items.Length == 2 && feedback.Keycap.Source == next &&
            feedback.Keycap.Caps.Items[0].Source == origin, "each key retains its origin");
        var settings = Settings with { KeyPulseEnabled = true, VelocityStretchStrength = 0 };
        var animator = new ShellCursorAnimator();
        int frames = 0;
        foreach (var x in new[] { -300, -287 })
        {
            var snapshot = new CursorSnapshot(x, 200, CursorState.Arrow, true, false, false, 0)
                { Keycap = feedback.Keycap };
            animator.Step(snapshot, settings, 96, (x + 301L) * Stopwatch.Frequency / 60, 1f / 60,
                (_, _, _) => frames++, viaHelper: true);
        }
        Check(frames == 2, "held keycap compensates native position-only move");
        feedback.Step(.31);
        Check(!feedback.Active && feedback.Keycap.Source == default, "expired keycap forgets origin");
        Console.WriteLine("PASS keycap screen anchor, edge direction, native hold motion, coexistence and expiry");
    }

    private static void StationaryBurst()
    {
        var feedback = new InputFeedback();
        var renderer = new KeycapRenderer();
        var a = new KeyOrigin(new Vector2(-300, 140), 1.5f, Native: true);
        feedback.Tap(0x20, KeyboardEffect.Symbols, a);
        feedback.Step(.19);
        var frame = feedback.Keycap;
        var original = frame.Burst!.Items[0];
        Rect Bounds(KeyboardViewport viewport)
        {
            var group = new DrawingGroup();
            using (var dc = group.Open())
                renderer.DrawBurst(dc, frame, Center, 1, 1, Colors.Orange, 1, viewport);
            var b = group.Bounds;
            return new Rect(b.X * viewport.PixelsPerDip + viewport.Left, b.Y * viewport.PixelsPerDip + viewport.Top,
                b.Width * viewport.PixelsPerDip, b.Height * viewport.PixelsPerDip);
        }
        var old = Bounds(new KeyboardViewport(-404, 40, 1.5));
        // The native frame moves with the hotspot. Its contents must move
        // in the opposite direction, including after a change in scale.
        var moved = Bounds(new KeyboardViewport(-360, 57, 1));
        Check(!old.IsEmpty && (old.TopLeft - moved.TopLeft).Length < .001 &&
            (old.BottomRight - moved.BottomRight).Length < .001, "screen-locked native burst");
        feedback.Tap(0x21, KeyboardEffect.Symbols, new(new(2660, 900), 2));
        Check(old == Bounds(new KeyboardViewport(-404, 40, 1.5)), "desktop burst must not duplicate in native bitmap");
        var layer = new DrawingGroup();
        using (var dc = layer.Open())
            renderer.DrawLocated(dc, original, new KeyboardViewport(-470, 15, 1.25), 1, Colors.Orange);
        var screen = original.ScreenPosition;
        Check(layer.Bounds.Contains(new Point((screen.X + 470) / 1.25, (screen.Y - 15) / 1.25)),
            "detached glyph projects into its own layer");
        Console.WriteLine("PASS independent emission layers, native movement compensation and cross-DPI projection");
    }

    private static void KeyboardFrames()
    {
        int cases = 0;
        foreach (var effect in Enum.GetValues<KeyboardEffect>())
        foreach (double zoom in new[] { .5, 1, 2 })
        foreach (uint dpi in new uint[] { 96, 144, 192 })
        {
            var settings = Settings with { KeyPulseEnabled = true, KeyEffect = effect,
                KeycapSize = zoom, KeyGlyphSize = zoom, VelocityStretchStrength = 0 };
            var feedback = new InputFeedback();
            var state = CursorState.Arrow;
            var surface = Create(settings, state);
            var rest = Pixels(surface);
            var anchor = MorphCursor.App.OverlayWindow.NormalAnchor(settings, settings.SizeFor(state));
            Check(anchor == MorphCursor.App.OverlayWindow.NormalAnchor(
                settings with { KeyPulseEnabled = false }, settings.SizeFor(state)),
                "keyboard layers must not enlarge the moving window");
            // The local preview below still draws the entire effect.
            anchor = Math.Max(anchor, KeyboardLayout.Radius(settings) +
                (effect == KeyboardEffect.Keycap ? 0 : Math.Ceiling(12 * settings.SizeFor(state))));
            var sample = new CursorSnapshot(300, 200, state, true, false, false, 0);
            var drawing = new DrawingGroup();
            var anim = new ShellCursorAnimator();
            int width = 0, tip = -1, draws = 0;
            void Present(int _, BitmapSource image, int hotspot)
            {
                if (draws++ == 0) { width = image.PixelWidth; tip = hotspot; }
                Check(width == image.PixelWidth && tip == hotspot && width <= 256, "keyboard moved native hotspot");
            }
            for (int frame = 0; frame < 75; ++frame)
            {
                if (frame is 2 or 4 or 6 or 9 or 14) feedback.Tap(0x20, effect);
                if (frame == 16) feedback.Tap(65, effect, holdId: 1);
                if (frame == 41) feedback.Release(1);
                feedback.Step(1d / 60);
                var cap = feedback.Keycap;
                if (cap.Visible)
                {
                    var edge = cap with { Left = frame % 2 == 0, Below = frame % 3 == 1 };
                    surface.SetFeedback(0, edge);
                    Step(surface, state);
                    using (var dc = drawing.Open()) surface.RenderContent(dc);
                    var b = drawing.Bounds;
                    Check(b.Left >= 96 - anchor && b.Top >= 96 - anchor &&
                        b.Right <= 96 + anchor && b.Bottom <= 96 + anchor, $"key drawing clipped {effect} {zoom} {b}");
                    if (frame == 12)
                        Check(Pixels(surface, true).SequenceEqual(rest) && !Pixels(surface).SequenceEqual(rest),
                            "key changes without moving pointer");
                }
                anim.Step(sample with { Keycap = cap }, settings, dpi, frame * Stopwatch.Frequency / 60, 1f / 60,
                    Present, viaHelper: dpi != 96);
            }
            Check(draws > 5 && !feedback.Active, "keyboard draws and settles");
            ++cases;
        }
        Console.WriteLine($"PASS {cases} keyboard layouts, constant bitmap sizes and hotspots, masks and bounds");
    }

    private static void KeycapBounds()
    {
        var art = new KeycapRenderer();
        var bounds = new DrawingGroup();
        foreach (byte key in new byte[] { 8, 13, 0x20, 0x25, 0x41, 0x24, 0x87, KeycapFrame.Mask })
        foreach (bool left in new[] { false, true })
        foreach (bool below in new[] { false, true })
        for (int i = 0; i < 44; ++i)
        {
            using (var dc = bounds.Open())
                art.Draw(dc, new KeycapFrame(key, i / 100f, left, below), default, 1, Colors.MediumPurple);
            var b = bounds.Bounds;
            Check(!b.IsEmpty && b.Left > -84 && b.Top > -64 && b.Right < 84 && b.Bottom < 64,
                $"keycap clipped at {i} {b}");
            if (!left && !below)
                Check(b.Left > 0 && b.Right < 84 && b.Top > -50 && b.Bottom <= 0, $"native keycap {b}");
        }
    }

    private static CursorSurface Create(CursorSettings settings, CursorState state)
    {
        var surface = new CursorSurface();
        surface.Configure(settings);
        surface.ResetNativeFrame(state);
        Step(surface, state);
        return surface;
    }

    private static void Step(CursorSurface surface, CursorState state) =>
        surface.UpdateCursor(Center, state, false, false, 1d / 120, Vector2.Zero, 120, 0);

    private static int[] Pixels(CursorSurface surface, bool hideKey = false)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) surface.RenderContent(dc, keycapScale: hideKey ? 0 : 1);
        var image = new RenderTargetBitmap(192, 192, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var pixels = new int[192 * 192];
        image.CopyPixels(pixels, 192 * 4, 0);
        return pixels;
    }

    private static void SizeTransitions()
    {
        var surface = Create(Settings, CursorState.Arrow);
        Step(surface, CursorState.Link);
        Check(surface.IsSizeTransitioning && surface.VisibleSize == .6, "link starts at visible arrow size");
        for (int i = 0; i < 6; i++) Step(surface, CursorState.Link);
        var mid = surface.VisibleSize;
        Check(Math.Abs(mid - 1.2) < 1e-6, "link midpoint");
        Step(surface, CursorState.Arrow);
        Check(surface.VisibleSize == mid, "no jump on reversal");
        Step(surface, CursorState.Arrow);
        var reversed = surface.VisibleSize;
        Check(reversed < mid && reversed > .6, "size reverses smoothly");
        Step(surface, CursorState.ResizeVertical);
        Check(surface.CurrentState == CursorState.ResizeVertical && surface.TransitionProgress == 1 &&
            surface.IsAnimating && surface.VisibleSize == reversed, "immediate resize glyph, continuous size");
        for (int i = 0; i < 20; i++) Step(surface, CursorState.ResizeVertical);
        Check(surface.VisibleSize == 2 && !surface.IsAnimating && !surface.FrameChanged, "resize settles");
    }

    private static void Feedback(CursorState state)
    {
        var surface = Create(new CursorSettings { BaseStyle = CursorBaseStyle.CutArrow, CursorSize = 2 }, state);
        var rest = Pixels(surface);
        double Bottom(double wheel)
        {
            surface.SetFeedback(wheel, default);
            Check(surface.FeedbackChanged && surface.IsAnimating, $"wake {state}");
            Step(surface, state);
            Check(surface.FrameChanged && !surface.FeedbackChanged, $"apply {state}");
            var group = new DrawingGroup();
            using (var dc = group.Open()) surface.RenderContent(dc);
            return group.Bounds.Bottom;
        }
        var up = Bottom(-.55);
        var down = Bottom(.55);
        Check(up < down, $"directional wheel {state}");
        var cap = new KeycapFrame((byte)'A', .12f);
        surface.SetFeedback(0, cap);
        Step(surface, state);
        var letter = Pixels(surface);
        Check(!letter.SequenceEqual(rest) && Pixels(surface, true).SequenceEqual(rest),
            $"keycap must not deform the cursor {state}");
        surface.SetFeedback(0, new KeycapFrame(0x0d, .12f));
        Step(surface, state);
        Check(!letter.SequenceEqual(Pixels(surface)), "different keys need distinct faces");
        surface.SetFeedback(0, cap);
        Step(surface, state);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 120; i++)
        {
            surface.SetFeedback(0, cap with { Age = .12f + .001f * i });
            Step(surface, state);
            Check(!surface.FrameChanged && !surface.IsAnimating, "unchanged feedback repainted");
        }
        Check(GC.GetAllocatedBytesForCurrentThread() == before, "unchanged feedback allocated");
        surface.SetFeedback(0, default);
        Check(surface.FeedbackChanged, "missing return to rest");
        Step(surface, state);
        Check(surface.FrameChanged && Pixels(surface).SequenceEqual(rest), $"residual distortion {state}");
        Step(surface, state);
        Check(!surface.FrameChanged && !surface.IsAnimating, "repeated resting frame");
    }

    private static void MiddleClickAtLargeSystemSize()
    {
        var settings = PresetCatalog.Create(CursorPreset.WindowsClassic) with
            { CursorSize = 1.47, LinkStyle = LinkCursorStyle.Hand };
        foreach (bool helper in new[] { false, true })
        foreach (var state in new[] { CursorState.Arrow, CursorState.Link })
        {
            var animator = new ShellCursorAnimator();
            var sample = new CursorSnapshot(100, 200, state, true, false, false, 0);
            int[]? last = null;
            int tick = 0;
            void Present(int slot, BitmapSource image, int tip)
            {
                var side = image.PixelWidth;
                Check(tip == (int)Math.Round(side * .375), "middle click changed the hotspot");
                last = new int[side * side];
                image.CopyPixels(last, side * 4, 0);
            }
            void Step(bool middle, int frames)
            {
                for (int i = 0; i < frames; ++i)
                    animator.Step(sample with { IsMiddleButtonDown = middle }, settings, 120,
                        tick++ * Stopwatch.Frequency / 120, 1f / 120, Present, viaHelper: helper);
            }
            Step(false, 4);
            var rest = last!;
            Step(true, 14);
            Check(!rest.SequenceEqual(last!), $"middle response missing on {state}, helper={helper}");
            Step(false, 150);
            Check(rest.SequenceEqual(last!), $"middle release on {state}, helper={helper}");
        }
        Console.WriteLine("PASS Windows Classic 147%, 125% DPI middle press and release, native and helper");
    }

    private static void ShellFeedback(bool helper)
    {
        var animator = new ShellCursorAnimator();
        var settings = Settings with { VelocityStretchStrength = 0, RefreshRate = 60, KeyPulseEnabled = true };
        var sample = new CursorSnapshot(100, 200, CursorState.Arrow, true, false, false, 0);
        var frames = new List<int[]>();
        void Present(int slot, BitmapSource image, int hotspot)
        {
            var side = image.PixelWidth;
            Check(hotspot == (int)Math.Round(side * .375), "input changed click hotspot");
            var pixels = new int[side * side];
            image.CopyPixels(pixels, side * 4, 0);
            frames.Add(pixels);
        }
        int tick = 0;
        foreach (var frame in new[] { sample, sample with { WheelPull = .55 },
            sample with { Keycap = new KeycapFrame(0x20, .12f) }, sample })
        for (int i = 0; i < 4; i++)
            animator.Step(frame, settings, 144, tick++ * Stopwatch.Frequency / 60, 1f / 60, Present, viaHelper: helper);
        Check(frames.Count == 4 && !frames[0].SequenceEqual(frames[1]) && !frames[0].SequenceEqual(frames[2]) &&
            frames[0].SequenceEqual(frames[3]), $"shell input and exact restoration, helper={helper}");
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}

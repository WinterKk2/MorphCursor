using System.Diagnostics;
using System.Numerics;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.App.Rendering;
using MorphCursor.Core;
using Point = System.Windows.Point;

internal static class ShellPerfTests
{
    internal static void Run()
    {
        MeasureTransitions();
        ExerciseText();
        ExerciseSteadyShapes();
        foreach (var helper in new[] { true, false })
        foreach (var stretch in new[] { 0d, 0.28d })
            Exercise(helper, stretch);
        Console.WriteLine("PASS Shell settled press, position-only wake, release, spinner and DPI changes");
    }

    // For comparing builds on the same machine. Timing and allocation cover
    // drawing only. CopyPixels and hashing stay outside the measured section.
    private static void MeasureTransitions()
    {
        const int side = 80;
        var target = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        var pixels = new byte[side * side * 4];
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var states = new[] { CursorState.Link, CursorState.Text, CursorState.Link, CursorState.Arrow };
        long elapsed = 0, allocated = 0;
        int frames = 0;
        foreach (var style in new[] { CursorBaseStyle.Chevron, CursorBaseStyle.CutArrow,
            CursorBaseStyle.WindowsArrow, CursorBaseStyle.Dot })
        foreach (var link in new[] { LinkCursorStyle.Hand, LinkCursorStyle.Circle })
        {
            var surface = new CursorSurface();
            surface.Configure(new CursorSettings { BaseStyle = style, LinkStyle = link, TransitionSpeed = 12 });
            for (int pass = 0; pass < 2; pass++)
            foreach (var state in states)
            for (int i = 0; i < 16; i++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                var start = Stopwatch.GetTimestamp();
                surface.UpdateCursor(new Point(40, 40), state, false, false, 1d / 120,
                    new Vector2(310, -155), 120, 0);
                target.Clear();
                using (var dc = visual.RenderOpen()) surface.RenderContent(dc);
                target.Render(visual);
                if (pass == 0) continue;
                elapsed += Stopwatch.GetTimestamp() - start;
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                frames++;
                target.CopyPixels(pixels, side * 4, 0);
                digest.AppendData(pixels);
            }
        }
        Console.WriteLine($"Morph transitions {frames} frames, {allocated / frames} B/frame, " +
            $"{elapsed * 1e6 / Stopwatch.Frequency / frames:F1} us/frame, pixels {Convert.ToHexString(digest.GetHashAndReset())}");
    }

    private static void ExerciseText()
    {
        const int hz = 144;
        var settings = new CursorSettings { RefreshRate = hz };
        var animator = new ShellCursorAnimator();
        var sample = new CursorSnapshot(100, 100, CursorState.Text, true, false, false, 0);
        var draws = 0;
        var wakes = 0;
        var tick = 0;
        var size = ShellCursorAnimator.FrameSize(settings, 144);
        var pixels = new int[size * size];
        void Present(int slot, BitmapSource image, int hotspot)
        {
            draws++;
            image.CopyPixels(pixels, size * 4, 0);
        }
        void Step()
        {
            animator.Step(sample, settings, 144, tick++ * Stopwatch.Frequency / hz, 1f / hz,
                Present, viaHelper: true);
            if (animator.PositionOnly) wakes++;
        }
        Step();
        var upright = pixels.ToArray();
        for (int i = 0; i < hz; i++)
        {
            sample = sample with { ScreenY = sample.ScreenY + 2 };
            Step();
        }
        Console.WriteLine($"Vertical I-beam {hz} moves: {draws - 1} image updates, {wakes} position updates");
        if (draws != 1 || wakes != hz) throw new InvalidOperationException("I-beam should move without repainting");
        sample = sample with { ScreenX = sample.ScreenX + 100 };
        Step();
        if (pixels.SequenceEqual(upright)) throw new InvalidOperationException("I-beam tilt lost");
        for (int i = 0; i < hz; i++) Step();
        if (!pixels.SequenceEqual(upright)) throw new InvalidOperationException("I-beam did not return upright");
    }

    private static void ExerciseSteadyShapes()
    {
        foreach (var state in Enum.GetValues<CursorState>())
        {
            if (state == CursorState.Unknown) continue;
            var surface = new CursorSurface();
            surface.Configure(new CursorSettings());
            surface.ResetNativeFrame(state);
            void Step() => surface.UpdateCursor(new Point(40, 40), state, false, false,
                1d / 144, Vector2.Zero, 144, 0);
            Step();
            if (!surface.FrameChanged) throw new InvalidOperationException($"Missing initial {state} image");
            Step();
            if (surface.FrameChanged != (state is CursorState.Wait or CursorState.AppStarting))
                throw new InvalidOperationException($"Wrong redraw decision for stationary {state}");
        }
    }

    private static void Exercise(bool helper, double stretch)
    {
        const int hz = 120;
        var animator = new ShellCursorAnimator();
        var settings = new CursorSettings { RefreshRate = hz, VelocityStretchStrength = stretch };
        var sample = new CursorSnapshot(100, 100, CursorState.Arrow, true, false, false, 0);
        var tick = 0;
        var draws = 0;
        uint dpi = 96;

        void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException($"{message} (helper={helper}, stretch={stretch}, tick={tick})");
        }

        void Present(int slot, BitmapSource image, int hotspot)
        {
            Check(!animator.PositionOnly, "image and position wake must be mutually exclusive");
            Check(image.PixelWidth == ShellCursorAnimator.FrameSize(settings, dpi), "stale frame size");
            draws++;
        }

        bool Step() => animator.Step(sample, settings, dpi, tick++ * Stopwatch.Frequency / hz,
            1f / hz, Present, viaHelper: helper);

        Step();
        Check(draws == 1 && !animator.PositionOnly, "first image");
        sample = sample with { IsLeftButtonDown = true };
        Check(Step(), "press must animate even when the native budget defers it");
        if (!helper) Check(draws == 1, "native throttle");
        for (int i = 0; i < hz; i++) Step();
        var pressed = draws;
        Check(pressed > 1, "press was never painted");
        for (int i = 0; i < hz; i++)
        {
            if (stretch == 0) sample = sample with { ScreenX = sample.ScreenX + 2 };
            Check(!Step() && draws == pressed, "settled press repainted");
            Check(animator.PositionOnly == (helper && stretch == 0), "missing or redundant position wake");
        }
        Check(!Step() && !animator.PositionOnly, "stationary pointer woke helper");
        sample = sample with { IsLeftButtonDown = false };
        Check(Step(), "release was skipped");
        for (int i = 0; i < 2 * hz; i++) Step();
        Check(draws > pressed && !Step(), "release did not finish");
        var released = draws;
        dpi = 144;
        Step();
        Check(draws == released + 1, "DPI change needs a new image");
        sample = sample with { State = CursorState.AppStarting };
        for (int i = 0; i < 12; i++) Check(Step(), "spinner paused");
        Check(draws > released + 2, "spinner not redrawn");
    }
}

using System.Diagnostics;
using System.Windows.Media.Imaging;
using MorphCursor.App.Rendering;
using MorphCursor.Core;

internal static class ShellPerfTests
{
    internal static void Run()
    {
        foreach (var helper in new[] { true, false })
        foreach (var stretch in new[] { 0d, 0.28d })
            Exercise(helper, stretch);
        Console.WriteLine("PASS Shell settled press, position-only wake, release, spinner and DPI changes");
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

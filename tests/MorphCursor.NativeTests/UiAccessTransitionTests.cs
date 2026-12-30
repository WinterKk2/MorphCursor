using System.IO.MemoryMappedFiles;
using MorphCursor.App.Rendering;
using System.Windows.Media.Imaging;
using MorphCursor.App.Interop;
using MorphCursor.App.Services;
using MorphCursor.Core;
using CursorApp = MorphCursor.App.App;

// Use a private mailbox as the host. No windows, cursor installation or input.
internal static class UiAccessTransitionTests
{
    internal static void Run()
    {
        var settings = new CursorSettings();
        bool Eligible(CursorSettings? options = null, bool running = true, bool secure = false,
            bool shell = true, bool elevated = false, bool fullscreen = false) =>
            CursorApp.AllowsUiAccess(options ?? settings, running, secure, shell, elevated, fullscreen);
        Check(Eligible() && Eligible(settings with { ShellCursorAnimation = false }), "UIAccess enabled");
        Check(!Eligible(shell: false) && !Eligible(running: false) && !Eligible(secure: true) &&
            !Eligible(elevated: true) && !Eligible(fullscreen: true), "desktop/pause/yield");
        Check(!CursorApp.AllowsUiAccess(settings, true, false, true, false, false, staticOnly: true),
            "never use helper over a match or security dialog");
        var lobby = new ProtectedShellDetector.ProtectedShellHit(false, true, 144);
        var desktop = new ProtectedShellDetector.ProtectedShellHit(false, false, 144);
        Check(CursorApp.ShouldHoldNativeShell(settings, desktop, false, true, false) &&
            !CursorApp.ShouldHoldNativeShell(settings, desktop, false, true, true) &&
            !CursorApp.ShouldHoldNativeShell(settings, desktop, false, false, false) &&
            !CursorApp.ShouldHoldNativeShell(settings, desktop, true, true, false) &&
            !CursorApp.ShouldHoldNativeShell(settings, desktop with { StaticOnly = true }, false, true, false) &&
            !CursorApp.ShouldHoldNativeShell(settings, lobby, false, true, false), "native hold tracks actual display route");
        Check(lobby.CanSendFrames && !(lobby with { StaticOnly = true }).CanSendFrames &&
            !(lobby with { IsElevated = false }).CanSendFrames, "native frame routing");
        var work = new NativeMethods.Rect { Left = -1920, Top = 0, Right = 0, Bottom = 1040 };
        Check(NativeMethods.CoversWorkArea(work, work) &&
            NativeMethods.CoversWorkArea(work with { Right = 1920, Bottom = 1080 }, work) &&
            !NativeMethods.CoversWorkArea(work with { Bottom = 560 }, work) &&
            !NativeMethods.CoversWorkArea(work, default), "taskbar inset, spanning view and small flyout");
        var taskView = desktop.ForDisplay(ProtectedShellDetector.ForegroundKind.TaskView, false, true);
        Check(taskView.TaskView && taskView.IsProtected && taskView.CanSendFrames &&
            !CursorApp.AllowsUiAccess(settings, true, false, taskView.IsProtected, false, false, taskView.StaticOnly, taskView.TaskView)
            && CursorVisibilityPolicy.ShouldUseStaticTheme(settings, true, false, taskView.IsProtected, false, false),
            "task view uses OS cursor even across empty and transparent regions");
        var plain = (desktop with { TaskView = true }).ForDisplay(ProtectedShellDetector.ForegroundKind.Normal, false, false);
        Check(plain.UseOriginalCursor && plain.StaticOnly && !plain.CanSendFrames, "Win+Tab without fallback");
        Check(!desktop.ForDisplay(ProtectedShellDetector.ForegroundKind.TaskView, true, true).TaskView &&
            !desktop.ForDisplay(ProtectedShellDetector.ForegroundKind.Normal, false, true).IsProtected,
            "Alt+Tab and returning to the desktop are unaffected");
        var start = desktop.ForDisplay(ProtectedShellDetector.ForegroundKind.StartOrSearch,
            false, true, insideForeground: true);
        Check(start.MenuSurface && start.CanSendFrames && !start.StaticOnly &&
            !desktop.ForDisplay(ProtectedShellDetector.ForegroundKind.StartOrSearch, false, true).IsProtected,
            "protect only Start bounds on a transient desktop hit");
        var original = desktop.ForDisplay(ProtectedShellDetector.ForegroundKind.StartOrSearch,
            false, false, insideForeground: true);
        Check(original.StaticOnly && original.UseOriginalCursor && !original.CanSendFrames &&
            !CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Arrow, false, true, staticOnly: original.StaticOnly),
            "Start returns a visible Windows cursor when fallback is disabled");
        Check((desktop with { MenuSurface = true }).ForDisplay(ProtectedShellDetector.ForegroundKind.Normal,
            false, true).CanSendFrames, "Start child hit before focus change");
        var match = lobby.ForDisplay(ProtectedShellDetector.ForegroundKind.Match, false, false);
        Check(!match.CanSendFrames && match.StaticOnly, "match takes priority over elevated lobby");
        var obscured = new ProtectedShellDetector.ProtectedShellHit(false, false, 96, Obscured: true);
        Check(obscured.ForDisplay(ProtectedShellDetector.ForegroundKind.Normal, false, true).StaticOnly &&
            !obscured.ForDisplay(ProtectedShellDetector.ForegroundKind.Normal, false, false).StaticOnly,
            "obscuring popups honor fallback preference");
        Check(!Eligible(settings with { HideNativeCursor = false }) &&
            !Eligible(settings with { ShellCursorFallback = false }), "disabled display settings");

        var arrow = new CursorSnapshot(5, 6, CursorState.Arrow, true, false, false, 0);
        var animator = new ShellCursorAnimator();
        var slots = new HashSet<int>();
        foreach (var state in Enum.GetValues<CursorState>())
        {
            var sample = arrow with { State = state };
            Check(CursorApp.SupportsUiAccessFrame(sample, settings, 144) == (state != CursorState.Unknown),
                $"UIAccess shape {state}");
            if (state == CursorState.Unknown) continue;
            var emitted = false;
            animator.Step(sample, settings, 144, 1, 1f / 144, (slot, bitmap, tip) =>
            {
                var side = bitmap.PixelWidth;
                var pixels = new int[side * side];
                bitmap.CopyPixels(pixels, side * 4, 0);
                Check(slots.Add(slot) && tip > 0 && tip < side && pixels.Any(p => p != 0),
                    $"distinct visible helper frame {state}");
                emitted = true;
            }, viaHelper: true);
            Check(emitted, $"immediate UIAccess frame for {state}");
        }
        Check(!CursorApp.SupportsUiAccessFrame(arrow with { IsVisible = false }, settings, 96) &&
            !CursorApp.SupportsUiAccessFrame(arrow, settings with { CursorSize = 3 }, 192),
            "hidden or oversized cursor");

        using var channel = new PointerChannel();
        using var host = MemoryMappedFile.OpenExisting(channel.Name);
        using var view = host.CreateViewAccessor(0, PointerChannel.Capacity);
        using var wake = EventWaitHandle.OpenExisting(channel.Name + ".Wake");
        var image = BitmapSource.Create(1, 1, 96, 96, System.Windows.Media.PixelFormats.Pbgra32,
            null, new[] { -1 }, 4);
        Check(channel.ReadFrameState() == PointerFrameState.Inactive, "no frame before Submit");
        var before = PointerChannel.Now;
        channel.Submit(NativeMethods.IdcArrow, image, 0);
        var deadline = PointerChannel.Now + PointerChannel.FirstFrameTimeoutMs;
        var first = view.ReadInt32(20);
        Check(channel.ReadFrameState(now: before + PointerChannel.FirstFrameTimeoutMs - 1)
            == PointerFrameState.Pending, "wait for first frame without flashing fallback");
        channel.Submit(NativeMethods.IdcArrow, image, 0);
        Check(first == view.ReadInt32(20) && channel.ReadFrameState(now: deadline) == PointerFrameState.Rejected,
            "repeated animation frames cannot extend the wait");
        Check(wake.WaitOne(0), "notify host about the submitted image");
        channel.Hide();
        Check(wake.WaitOne(0) && view.ReadInt32(12) == 0, "notify host to hide immediately");
        channel.UpdatePosition();
        channel.Hide();
        Check(!wake.WaitOne(0), "no redundant wake while hidden");

        view.Write(28, first);
        var reentry = PointerChannel.Now;
        channel.Submit(NativeMethods.IdcHand, image, 0);
        var current = view.ReadInt32(20);
        Check(current != first && channel.ReadFrameState(now: reentry) == PointerFrameState.Pending,
            "a delayed acknowledgement cannot hide the native cursor on re-entry");
        view.Write(28, current);
        Check(channel.ReadFrameState(now: long.MaxValue) == PointerFrameState.Presented,
            "a visible frame stays valid at rest");
        view.Write(28, 0);
        Check(channel.ReadFrameState(wasPresented: true, now: reentry) == PointerFrameState.Rejected,
            "lost visible frame falls back immediately");
        view.Write(28, -current);
        Check(channel.ReadFrameState(now: reentry) == PointerFrameState.Rejected, "occluded first frame");
        channel.Hide();
        Check(channel.ReadFrameState() == PointerFrameState.Inactive, "old rejection cannot survive exit");
        var retry = new FrameRetry();
        long clock = 10_000;
        foreach (var delay in new[] { 200, 600, 1500, 4000, 4000 })
        {
            retry.Block(clock);
            Check(retry.Waiting && !retry.TryResume(clock + delay - 1) &&
                retry.TryResume(clock + delay) && !retry.Waiting && !retry.TryResume(clock + delay + 1),
                "bounded retry in the same foreground window");
            clock += delay;
        }
        var attempt = PointerChannel.Now;
        channel.Submit(NativeMethods.IdcArrow, image, 0);
        var resumed = view.ReadInt32(20);
        Check(resumed != current && channel.ReadFrameState(now: attempt) == PointerFrameState.Pending,
            "preserve the native fallback during retry despite the old acknowledgement");
        view.Write(28, resumed);
        Check(channel.Presented, "a new frame is confirmed without a focus change");
        retry.Reset();
        retry.Block(clock);
        Check(retry.TryResume(clock + 200), "successful handoff clears backoff");
        retry.Block(clock);
        retry.Reset();
        Check(!retry.TryResume(long.MaxValue), "cancel pending retries on exit");
        channel.Hide();
        Console.WriteLine("PASS UIAccess entry, timeout, exit, re-entry, occlusion, retry, shape and pause gates");
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }
}

using MorphCursor.Core;

internal static class InputSettingsTests
{
    private static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    internal static void Sizes()
    {
        var old = CursorThemeCodec.Deserialize("""{"settings":{"cursorSize":0.88}}""").Settings;
        Check(old.WheelPullEnabled && !old.KeyPulseEnabled, "new feedback defaults");
        Check(old.ShowKeyLetters, "legacy settings default to displaying labels");
        foreach (var enabled in new[] { false, true })
        {
            var local = old with { ShowKeyLetters = enabled };
            var saved = System.Text.Json.JsonSerializer.Serialize(local.Normalize());
            var restored = System.Text.Json.JsonSerializer.Deserialize<CursorSettings>(saved)!;
            var imported = CursorThemeCodec.Deserialize("""{"settings":{"showKeyLetters":false}}""").Settings;
            Check(restored.ShowKeyLetters == enabled &&
                PresetProfiles.ApplyGlobalSettings(imported, restored).ShowKeyLetters == enabled &&
                !CursorThemeCodec.Serialize(local).Contains("showKeyLetters"), "local reveal preference only");
        }
        var s = old;
        foreach (var state in Enum.GetValues<CursorState>())
        {
            Check(old.SizeFor(state) == .88, "legacy settings");
            s = s with { ShapeSizes = s.ShapeSizes.Set(state, .5 + (int)state * .1) };
        }
        s = CursorThemeCodec.Deserialize(CursorThemeCodec.Serialize(s)).Settings with { CursorSize = 2.9 };
        foreach (var state in Enum.GetValues<CursorState>())
            Check(s.SizeFor(state) == (state == CursorState.Unknown ? 2.9 : .5 + (int)state * .1), $"size {state}");
        s = s with { ShapeSizes = s.ShapeSizes.Set(CursorState.Text, null).Set(CursorState.Link, 2.9),
            CursorSize = 2.2, KeyPulseEnabled = true, WheelPullEnabled = false };
        Check(s.SizeFor(CursorState.Text) == 2.2 && s.SizeFor(CursorState.Link) == 2.9, "explicit equal value");
        var profiles = new PresetProfiles(s);
        var other = profiles.Get(CursorPreset.NeonTrail, s);
        Check(other.ShapeSizes == CursorSizes.Empty && !other.WheelPullEnabled && other.KeyPulseEnabled,
            "per-preset sizes and global preferences");
        Check(profiles.Get(s.Preset, other).ShapeSizes == s.ShapeSizes &&
            profiles.Reset(s.Preset, other).ShapeSizes == CursorSizes.Empty, "profile switch/reset");
        var malformed = (old with { ShapeSizes = new CursorSizes { Arrow = -1, Link = 10, Text = double.NaN } }).Normalize();
        Check(malformed.SizeFor(CursorState.Arrow) == .5 && malformed.SizeFor(CursorState.Link) == 3 &&
            malformed.SizeFor(CursorState.Text) == .88, "invalid input");
        Check(CursorThemeCodec.Deserialize("""{"settings":{"shapeSizes":null}}""").Settings.ShapeSizes ==
            CursorSizes.Empty, "legacy null");
    }

    internal static void Compatibility()
    {
        var native = new CursorSettings { RefreshRate = 165, PauseInFullscreen = true };
        var compatibility = native with { CompatibilityMode = true };
        Check(native.EffectiveRefreshRate == 165 && native.EffectivePauseInFullscreen, "default unchanged");
        Check(compatibility.EffectiveRefreshRate == 60 && !compatibility.EffectivePauseInFullscreen &&
            compatibility.PauseInFullscreen && compatibility.RefreshRate == 165, "preserve originals");
        var budget = new ShellFrameBudget();
        var draws = Enumerable.Range(0, 60).Count(i => budget.Due(i * System.Diagnostics.Stopwatch.Frequency / 60, compatibility, false));
        Check(draws == 30, "bounded native drawing");
        var restored = compatibility with { CompatibilityMode = false };
        Check(native == restored, "restore mode");
        Check(!CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Unknown, true, false) &&
            !CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Arrow, true, false, fullscreenYieldActive: true),
            "app-drawn cursor and match still yield");
    }

    internal static void Exclusions()
    {
        var s = new CursorSettings { ExcludedApps = " Magpie.EXE, mpv；LosslessScaling，测试 1.exe " }.Normalize();
        var list = new CursorExclusions(s.ExcludedApps);
        Check(list.Enabled && list.Matches("magpie") && list.Matches("MPV.exe") &&
            list.Matches("losslessscaling") && list.Matches("测试 1"), "exact names");
        Check(!list.Matches("") && !list.Matches("mpv-ui") && !list.Matches("magpie.helper") &&
            !new CursorExclusions(@" , *.exe; C:\x\mpv.exe").Enabled, "no wildcard, prefix or path matches");
        Check(!new CursorExclusions(null).Enabled && (s with { ExcludedApps = null! }).Normalize().ExcludedApps == "",
            "older profiles do not enable detection");
        Check(new PresetProfiles(s).Get(CursorPreset.NeonTrail, s).ExcludedApps == s.ExcludedApps, "global exclusions");
        const string output = "Window_Magpie_967EB565-6F73-4E94-AE53-00CC42592A22";
        Check(CursorExclusions.IsScalingSurface("Magpie.exe", output) &&
            CursorExclusions.IsScalingSurface("LosslessScaling", "LosslessScaling") &&
            !CursorExclusions.IsScalingSurface("LosslessScaling", "LosslessScalingBlk") &&
            !CursorExclusions.IsScalingSurface("Magpie", "Magpie_Main") &&
            !CursorExclusions.IsScalingSurface("mpv", output) &&
            !CursorExclusions.IsScalingSurface("LosslessScalingHelper", "LosslessScaling") &&
            !CursorExclusions.IsScalingSurface("LosslessScaling", output),
            "recognize the scaling output without excluding normal players or settings windows");
        Check(ProtectedShellClassifier.IsStartOrSearch("StartMenuExperienceHost") &&
            ProtectedShellClassifier.IsStartOrSearch("SearchHost") &&
            !ProtectedShellClassifier.IsStartOrSearch("SearchIndexer"), "menu host identity");
    }

    internal static void NativeScale()
    {
        Check(SystemCursorScale.ResolveCanvasSize(1.47, 120) == 60 &&
            SystemCursorScale.MinimumNativeSide(80, 120) == 100, "artwork remains at requested size");
        Check(SystemCursorScale.MinimumNativeSide(32, 120) == 40 &&
            SystemCursorScale.MinimumNativeSide(-1, 120) == 0 &&
            SystemCursorScale.MinimumNativeSide(256, 480) == 256, "native side bounds");
    }

    private static void HoldAndRelease()
    {
        var f = new InputFeedback();
        var source = new KeyOrigin(new(300, 150), 1.25f);
        f.Tap(source: source, holdId: 1);
        var caps = f.Keycap.Caps!;
        var target = f.Keycap.Target;
        for (int i = 0; i < 180; ++i)
        {
            f.Step(1d / 60);
            f.Tap(source: new(new(-500, -40), 1), holdId: 1);
        }
        Check(caps.Items.Length == 1 && caps.Items[0].Source == source && caps.Items[0].Target == target &&
            caps.Items[0].Depression == 1 && f.Animating && f.HasHeld && caps.Items[0].Charge > 2.5f,
            "repeat stays pressed at the same position while charge keeps growing");
        f.Tap(holdId: 2);
        f.Step(.23);
        f.Release(1);
        f.Step(.04);
        Check(caps.Items.Length == 2 && caps.Items[0].Depression is > 0 and < 1 &&
            !caps.Items[0].Held && caps.Items[1].Held, "release one masked key without losing another");
        f.Step(.29);
        Check(caps.Items[0].Lift > 140 && caps.Items[1].Lift == 0, "unbounded charged key rises higher independently");
        f.Step(.45);
        Check(caps.Items.Length == 1 && f.IsHeld(2), "held key survives other exits");
        f.Release(2);
        f.Tap(holdId: 2);
        f.Release(2);
        Check(caps.Items.Length == 2 && !f.HasHeld, "real re-tap between frames creates a new keycap");
        f.Step(.6);
        Check(!f.Active, "released caps finish");
        float Height(double duration, float top)
        {
            f.Tap(source: source, bounds: new(0, top, 1000, 700), holdId: 3);
            for (int i = 0; i < 20; i++) f.Step(duration / 20);
            var held = f.Keycap;
            Check(held.Lift == 0, "no lift until release");
            f.Release(3);
            f.Step(.13 * (1 + .92 * Math.Sqrt(held.Charge)));
            float lift = f.Keycap.Lift;
            Check(source.Center.Y + (held.Target.Y - lift - 26) * source.Scale >= top - .01,
                "cap stays within top edge");
            f.ClearKeycap();
            return lift;
        }
        var low = Height(.45, -2500);
        var mid = Height(1.4, -2500);
        var high = Height(2.2, -2500);
        Check(Height(.08, -2500) == 0 && low > 0 && low < mid && mid < high && high > 1000 &&
            Height(1.4, 149) < 78, "unbounded keycap charge and monitor headroom");

        float Fire(int frames, int rate)
        {
            f.Tap(65, KeyboardEffect.KeyGlyph, source, holdId: 1);
            var sparks = f.Keycap.Burst!;
            for (int i = 0; i < frames; ++i)
            {
                f.Step(1d / rate);
                f.Tap(65, KeyboardEffect.KeyGlyph, source, holdId: 1);
            }
            Check(sparks.Items.Length == 1 && sparks.Items[0].Held, "no repeated explosions");
            if (frames >= 2 * rate) Check(f.Animating, "unbounded charge stays active while held");
            f.Release(1);
            var seed = sparks.Items[^1];
            Check(sparks.Items.Length == 1 && seed.Code == 65 && !seed.Held &&
                sparks.Items.ToArray().All(s => s.Source == source), "one launch from the saved origin");
            var early = (seed with { Age = .1f }).Offset;
            var late = (seed with { Age = .2f }).Offset;
            Check((early - seed.Offset).Length() > (late - early).Length(), "decelerating flight");
            for (int i = 0; i < 14; i++) f.Step(.25);
            Check(!f.Active, "no residual burst");
            return (late - seed.Offset).Length();
        }
        var tap = Fire(0, 60);
        var middle = Fire(30, 60);
        var strong = Fire(90, 60);
        var speedCapped = Fire(130, 60);
        Check(tap < middle && middle < strong && strong < speedCapped &&
            Math.Abs(middle - Fire(72, 144)) < .001,
            "charged burst ramps up smoothly and is frame-rate independent");
        // Verify speed caps at 4000 DIP/s around ~2s hold, while holding longer only extends
        // flight lifetime up to 3s without raising launch speed further.
        KeyBurst.Sprite LaunchAfter(double seconds, KeycapBounds b = default)
        {
            var origin = b.Right > b.Left ? new KeyOrigin(new(500, 400), 1f) : source;
            f.Tap(65, KeyboardEffect.KeyGlyph, origin, b, 1, holdId: 19);
            int steps = Math.Max(1, (int)Math.Round(seconds * 60));
            for (int i = 0; i < steps; ++i) f.Step(seconds / steps);
            f.Release(19);
            var launched = f.Keycap.Burst!.Items[0];
            f.ClearKeycap();
            return launched;
        }
        var at2s = LaunchAfter(2.1);
        var at3_5s = LaunchAfter(3.5);
        var at6s = LaunchAfter(6.0);
        Check(Math.Abs(at2s.Velocity.Length() - KeyBurst.MaxLaunchSpeed) < 1f &&
            Math.Abs(at3_5s.Velocity.Length() - KeyBurst.MaxLaunchSpeed) < 1f &&
            Math.Abs(at6s.Velocity.Length() - KeyBurst.MaxLaunchSpeed) < 1f &&
            at2s.FlightLifetime < at3_5s.FlightLifetime &&
            at3_5s.FlightLifetime < at6s.FlightLifetime &&
            Math.Abs(at6s.FlightLifetime - KeyBurst.MaxFlightLifetime) < .001f,
            "speed caps at 4000 DIP/s and further holding only extends lifetime up to 3s");
        // Verify full-charge glyph reflects cleanly inside monitor bounds when hitting screen edges.
        var monitor = new KeycapBounds(0, 0, 1000, 800);
        var centerOrigin = new KeyOrigin(new(500, 400), 1f);
        var bounced = LaunchAfter(5.0, monitor);
        Check(bounced.HasBounds && bounced.RawOffsetAt(bounced.FlightLifetime).Length() > 3000 &&
            Math.Abs(bounced.Velocity.Length() - KeyBurst.MaxLaunchSpeed) < 1f &&
            Math.Abs(bounced.FlightLifetime - KeyBurst.MaxFlightLifetime) < .001f,
            "max-duration bounced sprite travels multiple screen widths at capped 4000 DIP/s");
        var initialDir = System.Numerics.Vector2.Normalize(bounced.Velocity);
        bool sawReflection = false;
        for (int i = 1; i <= 60; i++)
        {
            var t = bounced.FlightLifetime * i / 60f;
            var pos = centerOrigin.Center + bounced.OffsetAt(t);
            Check(pos.X >= monitor.Left + 13.5f && pos.X <= monitor.Right - 13.5f &&
                pos.Y >= monitor.Top + 13.5f && pos.Y <= monitor.Bottom - 13.5f,
                $"bounced sprite escaped monitor bounds at {pos}");
            var curDir = System.Numerics.Vector2.Normalize(bounced.VelocityAt(t));
            if (System.Numerics.Vector2.Dot(curDir, initialDir) < 0.99f) sawReflection = true;
        }
        Check(sawReflection, "high-speed burst sprite reflects off monitor edge");
        bounced.GetFlightBounds(out var bMin, out var bMax);
        Check(bMin.X <= bounced.FlightEndOffset.X + .01f && bMax.X >= bounced.FlightEndOffset.X - .01f &&
            bMin.Y <= bounced.FlightEndOffset.Y + .01f && bMax.Y >= bounced.FlightEndOffset.Y - .01f,
            "flight bounds enclose bounced trajectory");
        foreach (var effect in new[] { KeyboardEffect.Symbols, KeyboardEffect.KeyGlyph })
        {
            foreach (var duration in new[] { 0, .08, .5, 1.6 })
            {
                f.Tap(65, effect, source, holdId: 31);
                for (int i = 0; i < 4; i++) f.Step(duration / 4);
                var b = f.Keycap.Burst!;
                var before = b.Items[0];
                f.Release(31);
                f.Release(31);
                Check(b.Items.Length == 1 && !b.Items[0].Held && b.Items[0].Code == before.Code &&
                    b.Items[0].ScreenPosition == before.ScreenPosition && b.Items[0].Tint == before.Tint,
                    "press and release keep exactly one glyph without recoloring or teleporting");
                f.ClearKeycap();
            }
        }
        f.Tap(KeycapFrame.Mask, KeyboardEffect.Symbols, source, holdId: 31);
        for (int i = 0; i < 40; ++i) f.Tap(KeycapFrame.Mask, KeyboardEffect.Symbols, source);
        Check(f.IsHeld(31) && !f.Keycap.HasPrintable, "overload never evicts the held anonymous seed");
        f.Reset();
        f.Release(31);
        Check(!f.Active && !f.HasHeld, "late release after reset cannot re-emit a key");
    }

    internal static void BurstOrigins()
    {
        HoldAndRelease();
        var a = new KeyOrigin(new(-2100, 378), 1.5f);
        var b = new KeyOrigin(new(720, -230), 1, Native: true);
        foreach (var effect in new[] { KeyboardEffect.Symbols, KeyboardEffect.KeyGlyph })
        {
            var f = new InputFeedback();
            f.Tap(0x20, effect, a);
            var burst = f.Keycap.Burst!;
            var first = burst.Items[0];
            Check(first.ScreenPosition == a.Center && !burst.HasNative, "first pose");
            f.Step(.125);
            var before = burst.Items[0].ScreenPosition;
            f.Tap(0x20, effect, b);
            Check(burst.Items[0].ScreenPosition == before && burst.Items[^1].ScreenPosition == b.Center &&
                burst.HasNative, "key on another monitor must not move existing sprites");
            f.Step(.125);
            var expected = (first with { Age = .25f }).ScreenPosition;
            Check(burst.Items[0].ScreenPosition == expected && burst.Items[0].Source == a, "source DPI retained");
            f.Step(.31);
            Check(burst.Items.Length == 1 && burst.Items[0].Source == b, "independent lifetimes");
            f.ClearKeycap();
            Check(!f.Active && burst.Items.IsEmpty && !burst.HasNative, "no retained positions");
        }
    }

    internal static void ConcurrentCaps()
    {
        var input = new InputFeedback();
        input.Tap((byte)'A');
        input.Step(.18);
        var caps = input.Keycap.Caps!;
        var first = caps.Items[0];
        input.Tap();
        Check(caps.Items.Length == 2 && first == caps.Items[0] && caps.Items[1].Age == 0 &&
            caps.Items[1].Label == "" && input.Keycap.HasPrintable, "new blank cap leaves older printable cap intact");
        input.Step(.25);
        Check(caps.Items.Length == 2 && caps.Items[0].Age > .42f &&
            caps.Items[0].Target == first.Target, "complete lifetime and fixed target");
        input.Step(.03);
        Check(caps.Items.Length == 1 && !input.Keycap.HasPrintable &&
            caps.Items[0].Code == KeycapFrame.Mask, "independent expiration and privacy");
        input.Step(.17);
        Check(!input.Active && caps.Items.IsEmpty, "idle after last cap");
        for (int i = 0; i < 6; ++i) input.Tap();
        Check(caps.Items.Length == 6, "multiple same-frame key downs");
        for (int i = 0; i < 6; ++i)
        for (int j = 0; j < i; ++j)
            Check(System.Numerics.Vector2.Distance(caps.Items[i].Target, caps.Items[j].Target) > 27,
                "distinct radial slots for rapid typing");
        input.ClearKeycap();
        Check(caps.Items.IsEmpty && input.Keycap == default, "clear all labels");
        foreach (int x in new[] { -1920, 0 })
        foreach (int y in new[] { -1080, 0 })
        {
            var source = new KeyOrigin(new(x, y), 1.5f);
            for (int i = 0; i < 4; i++)
            {
                input.Tap(0x20, KeyboardEffect.Keycap, source, new(-1920, -1080, 0, 0), 2);
                var t = input.Keycap.Target;
                Check((x == 0 ? -t.X : t.X) > 28 && (y == 0 ? -t.Y : t.Y) > 16, "inward edge choice");
            }
            input.ClearKeycap();
        }
        for (int i = 0; i < 8; i++) input.Tap(KeycapFrame.Mask, KeyboardEffect.KeyGlyph);
        foreach (var sprite in input.Keycap.Burst!.Items)
            Check((uint)(sprite.Code - KeyBurst.FirstSymbol) < KeyBurst.Symbols.Length, "no dot fallback");
        input.Reset();
    }

    internal static void KeyEffects()
    {
        var f = new InputFeedback();
        for (int i = 0; i < 80; ++i)
        {
            var previous = f.Keycap.Revision;
            f.Tap();
            Check(f.Keycap.Age == 0 && previous != f.Keycap.Revision && f.Keycap.Code == KeycapFrame.Mask, "retrigger masked");
            f.Step(.01);
        }
        f.ClearKeycap();
        for (int i = 0; i < 12; ++i) f.Tap((byte)'K', KeyboardEffect.Symbols);
        var burst = f.Keycap.Burst!;
        Check(burst.Items.Length == 12 && !f.Keycap.HasPrintable, "twelve taps create exactly twelve independent symbols");
        int quadrants = 0;
        foreach (var sprite in burst.Items)
        {
            Check(sprite.Offset == System.Numerics.Vector2.Zero, "start at visual centre");
            var p = (sprite with { Age = .25f }).Offset;
            quadrants |= 1 << ((p.X < 0 ? 1 : 0) | (p.Y < 0 ? 2 : 0));
            var index = sprite.Code - KeyBurst.FirstSymbol;
            Check((uint)index < KeyBurst.Symbols.Length && !char.IsLetterOrDigit(KeyBurst.Symbols[index]), "symbol only");
        }
        Check(quadrants == 15, "radial dispersion in every quadrant");
        f.Step(.32);
        f.Step(.3);
        Check(!f.Active && burst.Items.IsEmpty, "particle expiry");
        for (int i = 0; i < KeyBurst.Capacity + 32; i++) f.Tap((byte)'K', KeyboardEffect.KeyGlyph);
        Check(f.Keycap.HasPrintable && burst.Items.Length == KeyBurst.Capacity &&
            burst.Items[^1].Code == 'K', "bounded active glyphs");
        f.ClearKeycap();
        // High-rate multi-key bursts (e.g. 64 concurrent particles) survive full flight without premature eviction,
        // have organic speed variation, and only fast particles exceed the trail threshold.
        for (int i = 0; i < 64; i++) f.Tap((byte)('A' + (i % 26)), KeyboardEffect.KeyGlyph);
        Check(burst.Items.Length == 64, "high-rate burst keeps all 64 in-flight glyphs");
        var speeds = burst.Items.ToArray().Select(s => s.CurrentVelocity.Length()).ToArray();
        Check(speeds.Max() - speeds.Min() > 45 && speeds.Any(v => v > KeyBurst.TrailSpeedThreshold) &&
            speeds.Any(v => v < KeyBurst.TrailSpeedThreshold),
            $"expected varied launch speeds spanning trail threshold, got min={speeds.Min():0.0}, max={speeds.Max():0.0}");
        f.Step(.30);
        Check(burst.Items.Length == 64, "in-flight glyphs do not vanish mid-flight");
        Check(burst.Items.ToArray().All(s => s.CurrentVelocity.Length() < KeyBurst.TrailSpeedThreshold),
            "trails naturally fade as particles decelerate");
        f.Step(.01, keyboard: false);
        Check(!f.Active && burst.Items.IsEmpty, "clear on disable");
        var s = new CursorSettings { KeyPulseEnabled = true, KeyEffect = KeyboardEffect.KeyGlyph,
            KeycapSize = 1.85, KeyGlyphSize = .65, CompatibilityMode = true, ShowKeyLetters = true };
        var copy = CursorThemeCodec.Deserialize(CursorThemeCodec.Serialize(s)).Settings;
        Check(copy.KeycapSize == 1.85 && copy.KeyGlyphSize == .65 && copy.ShowKeyLetters, "size round trip");
        Check(copy.KeyEffect == KeyboardEffect.Symbols && copy.EffectiveKeyEffect == KeyboardEffect.KeyGlyph &&
            (s with { ShowKeyLetters = false }).Normalize().EffectiveKeyEffect == KeyboardEffect.Symbols,
            "scatter respects the local preference");
        var other = new PresetProfiles(s).Get(CursorPreset.NeonTrail, s.Normalize());
        Check(other.KeyEffect == KeyboardEffect.Symbols && other.EffectiveKeyEffect == KeyboardEffect.KeyGlyph &&
            other.KeycapSize == s.KeycapSize && other.KeyGlyphSize == s.KeyGlyphSize &&
            other.CompatibilityMode, "global motion settings");
        var malformed = (s with { KeycapSize = 99, KeyGlyphSize = double.NaN, KeyEffect = (KeyboardEffect)77,
            KeyHoldMode = (KeyboardHoldMode)99, KeyRepeatRate = 999 }).Normalize();
        Check(malformed.KeyEffect == KeyboardEffect.Keycap && malformed.KeycapSize == 2 && malformed.KeyGlyphSize == 1 &&
            malformed.KeyHoldMode == KeyboardHoldMode.Charge && malformed.KeyRepeatRate == 24 &&
            (s with { KeyRepeatRate = 0 }).Normalize().KeyRepeatRate == 2,
            "clamp sizes, hold mode and repeat rate");
        Check(CursorExclusions.IsScalingSurface("MagpieExperimental.exe", CursorExclusions.MagpieOutput),
            "Magpie Experimental scaling surface recognized");

        // Quick tap in charge mode stays on the seamless flight trajectory with zero charge pause.
        var burstTap = new InputFeedback();
        burstTap.Tap((byte)'A', KeyboardEffect.KeyGlyph, holdId: 7);
        burstTap.Step(.08);
        var beforeRelease = burstTap.Keycap.Burst!.Items[0];
        Check(beforeRelease.Held && !beforeRelease.Charging && beforeRelease.Offset.Length() > 12,
            "quick tap flies smoothly without pausing during ChargeDelay");
        burstTap.Release(7);
        var afterRelease = burstTap.Keycap.Burst!.Items[0];
        Check(!afterRelease.Held && Math.Abs(afterRelease.Age - .08f) < .001f &&
            (afterRelease.Offset - beforeRelease.Offset).Length() < .001f,
            "releasing within ChargeDelay continues seamless flight without reset");

        // Repeat hold mode distinguishes short taps from holds via RepeatInitialDelay.
        var rep = new InputFeedback();
        int emitted = 0;
        rep.BeginRepeat(42, (byte)'A', 0x41);
        Check(rep.IsHeld(42) && rep.HasHeld && rep.Animating, "repeat hold tracked");
        for (int i = 0; i < 15; i++)
            rep.StepRepeats(0.01, 24, _ => true, _ => emitted++);
        Check(emitted == 0, $"short 150ms tap at 24 Hz must not auto-repeat, got {emitted}");
        for (int i = 0; i < 120; i++)
            rep.StepRepeats(0.01, 10, _ => true, _ => emitted++);
        Check(emitted is >= 10 and <= 12, $"expected ~11 repeats after initial delay at 10 Hz, got {emitted}");
        emitted = 0;
        rep.StepRepeats(0.1, 10, _ => false, _ => emitted++);
        Check(!rep.IsHeld(42) && !rep.HasHeld && emitted == 0, "stale repeat auto-released when key is up");
        rep.BeginRepeat(43, (byte)'B', 0x42);
        rep.Release(43);
        Check(!rep.IsHeld(43) && !rep.HasHeld, "explicit release stops repeat");
    }

    internal static void Feedback()
    {
        foreach (var hz in new[] { 30, 60, 90, 120, 144, 165, 240 })
        {
            var up = new InputFeedback();
            var down = new InputFeedback();
            var fast = new InputFeedback();
            up.Roll(120);
            for (int i = 0; i < 8; i++) down.Roll(-15);
            fast.Roll(240);
            up.Tap();
            var min = 0d;
            var max = 0d;
            for (int i = 0; i < hz; i++)
            {
                up.Step(1d / hz);
                down.Step(1d / hz);
                fast.Step(1d / hz);
                Check(Math.Abs(up.WheelPull + down.WheelPull) < 1e-10, "opposite wheel/high resolution");
                if (i == 0) Check(fast.WheelPull < up.WheelPull && up.WheelPull < 0 && up.Keycap.Visible, "direction");
                min = Math.Min(min, up.WheelPull);
                max = Math.Max(max, up.WheelPull);
            }
            Check(min is > -.65 and < -.46 && max > 0, $"gesture amplitude or rebound {hz}");
            Check(!up.Active && !down.Active && !fast.Active, "one tap must end in exact rest");
            for (int i = 0; i < 2 * hz; i++)
            {
                up.Roll(i < hz ? short.MaxValue : short.MinValue);
                up.Tap();
                up.Step(1d / hz);
                Check(Math.Abs(up.WheelPull) <= 1 && up.Keycap.Visible, "bounded feedback");
            }
            Check(up.WheelPull > 0, "reversal");
            up.Step(1d / hz, false, false);
            Check(!up.Active, "disabled feedback");
            up.Tap();
            up.Roll(-120);
            up.Reset();
            Check(!up.Active, "clear on pause or game");
            up.Tap((byte)'A');
            up.Step(1d / hz);
            up.Tap((byte)'B');
            Check(up.Keycap.Label == "B" && up.Keycap.Caps!.Items.Length == 2 &&
                up.Keycap.Caps.Items[0].Label == "A" && up.WheelPull == 0, "rapid keys coexist");
            for (int i = 0; i < hz / 2; i++) up.Step(1d / hz);
            Check(!up.Active && up.Keycap == default, "forget label on fade");
        }
    }
}

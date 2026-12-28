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

    internal static void BurstOrigins()
    {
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
        Check(burst.Items.Length == 14 && !f.Keycap.HasPrintable, "opening spray plus every press before next frame");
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
        for (int i = 0; i < 100; i++) f.Tap((byte)'K', KeyboardEffect.KeyGlyph);
        Check(f.Keycap.HasPrintable && burst.Items.Length == KeyBurst.Capacity &&
            burst.Items[^1].Code == 'K', "bounded active glyphs");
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
        var malformed = (s with { KeycapSize = 99, KeyGlyphSize = double.NaN, KeyEffect = (KeyboardEffect)77 }).Normalize();
        Check(malformed.KeyEffect == KeyboardEffect.Keycap && malformed.KeycapSize == 2 && malformed.KeyGlyphSize == 1,
            "clamp sizes and mode");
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

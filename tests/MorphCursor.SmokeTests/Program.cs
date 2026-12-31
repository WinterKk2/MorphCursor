using System.Numerics;
using MorphCursor.Core;

if (OperatingSystem.IsWindows() && GuardTest.TryRunChild(args))
    return;

var tests = new (string Name, Action Run)[]
{
    ("Settings are clamped", SettingsAreClamped),
    ("Optional raw wheel and keyboard channels", RawFeedbackTests.Run),
    ("Opt-in totals without repeats, releases, protected input or effect coupling", RawFeedbackTests.Statistics),
    ("Opt-in mouse clicks, wheel directions, fractional detents and rollover", RawFeedbackTests.MouseStatistics),
    ("Screen travel, raw sensor distances, DPI changes and pause boundaries", RawFeedbackTests.MouseTravel),
    ("Absolute shape sizes follow, detach, reset and round-trip", InputSettingsTests.Sizes),
    ("Wheel and keyboard at 30-240 Hz, smooth input and idle", InputSettingsTests.Feedback),
    ("Every key press, bursts, masked input and size persistence", InputSettingsTests.KeyEffects),
    ("Detached symbols and letters keep their own physical emission point and scale", InputSettingsTests.BurstOrigins),
    ("Concurrent keycaps, edges, blank faces and random character fallback", InputSettingsTests.ConcurrentCaps),
    ("Optional compatibility mode preserves native preferences", InputSettingsTests.Compatibility),
    ("Application exclusions match exact process names", InputSettingsTests.Exclusions),
    ("Accessibility cursor padding preserves artwork size", InputSettingsTests.NativeScale),
    ("Clock deadlines respect rates, long stalls and resets", TimerDeadlines),
    ("UIAccess and native cursor pacing, throttling and recovery", ShellPacing),
    ("Low power mode persists across profiles without changing requested Hz", LowPowerRates),
    ("Finder detects rapid shakes across refresh rates and scale factors", FinderTests.Recognition),
    ("Finder ignores circles and quick corrections but recognizes diagonal shakes", FinderTests.Circle),
    ("Finder amplitude, stretch and spring return respond to input speed", FinderTests.Momentum),
    ("Finder ignores ordinary travel, jitter, drag and fullscreen", FinderTests.NoFalseTriggers),
    ("Finder zoom and three jelly profiles are independent", FinderTests.Options),
    ("Jelly preserves arrow tips, wing order and dot area through every direction", FinderTests.Shape),
    ("Jelly stretches, squashes, rebounds and settles", FinderTests.Rebound),
    ("Jelly handles DPI and variable frame intervals", FinderTests.ScaleAndTiming),
    ("Finder aborts on five mouse buttons or a keyboard press, never on movement", FinderTests.DownFlags),
    ("Finder resets on press, pause and disable", FinderTests.Interruptions),
    ("Finder maps filtered speed linearly up to all six zoom ceilings", FinderTests.LinearZoom),
    ("Finder retracts smoothly on taps and held buttons", FinderTests.ClickEase),
    ("Finder emits stars only for sustained shakes", FinderTests.StarTiming),
    ("Finder stars stay bounded and expire", FinderTests.StarLifetime),
    ("Finder timed hold and hold-until-moved shrink as configured", FinderTests.HoldDurationAndUntilMoved),
    ("Finder settings survive serialization and preset changes", FinderTests.Persistence),
    ("Stable versions upgrade matching previews but never downgrade", UpdateTests.CompareVersions),
    ("Untrusted or incomplete GitHub releases are rejected", UpdateTests.RejectBadReleases),
    ("Unsafe ZIP paths, size mismatches and corrupt hashes are rejected", UpdateTests.RejectBadArchives),
    ("Update checks throttle locally before hitting GitHub", UpdateTests.LocalUpdateCheckThrottles),
    ("Rust Beta prereleases are parsed safely without matching stable tags", UpdateTests.ParseRustBetaReleases),
    ("Legacy settings and themes map to safe follow pairs", FollowSettingsMigration),
    ("All three motion profiles converge at every supported rate", FollowProfilesConverge),
    ("Follow settings persist per preset", FollowProfilesPersist),
    ("Static theme covers pause, fullscreen and task switching", StaticPointerPolicy),
    ("Windows recovery helper waits for its owner and retries", () =>
    {
        if (OperatingSystem.IsWindows())
            GuardTest.OwnerExit();
    }),
    ("Invalid color uses fallback", InvalidColorUsesFallback),
    ("Pointer colors preserve alpha and support both contrast directions", PointerColorModes),
    ("Pointer colors survive theme round trips and preset switches", PointerColorPersistence),
    ("Legacy and invisible palettes retain a visible outline", PointerColorMigration),
    ("Link style defaults to circle", LinkStyleDefaultsToCircle),
    ("Hand link style is preserved", HandLinkStyleIsPreserved),
    ("Preset profiles remember link style", PresetProfilesRememberLinkStyle),
    ("Game Bar widgets and hosted children use native pointer", GameBarRouting),
    ("Task switcher and search survive hosted children", SwitcherRouting),
    ("Shell motion honors safety and preference gates", ShellAnimationGates),
    ("Elevated client windows animate while League matches yield", ElevatedClientRouting),
    ("Input switcher and third-party candidate popups stay local", InputSurfaceTests.Routing),
    ("Windows security UI uses static images without capturing shared hosts", WindowsSecuritySurfaceTests.Run),
    ("Shell motion survives preset changes", ShellAnimationPreferences),
    ("Shell fallback is enabled by default", ShellFallbackIsEnabledByDefault),
    ("Auto start is opt-in", AutoStartIsOptIn),
    ("Native cursor hiding is enabled by default", NativeCursorHidingIsEnabledByDefault),
    ("Presets have distinct behavior", PresetsHaveDistinctBehavior),
    ("Stage 4 presets use minimal base shapes", StageFourPresetsUseMinimalShapes),
    ("Preset profiles remember custom values", PresetProfilesRememberValues),
    ("Preset profiles survive JSON round-trip", PresetProfilesRoundTrip),
    ("Preset reset preserves global behavior", PresetResetPreservesGlobals),
    ("Taskbar classifier covers preview surfaces", TaskbarClassifierCoversPreviews),
    ("Task switcher surfaces use native fallback", TaskSwitcherSurfacesUseFallback),
    ("Quick Settings surfaces use native fallback", QuickSettingsSurfacesUseFallback),
    ("Windows text input panels and their children use the static pointer", TextInputPanelsUseFallback),
    ("Ordinary text fields and unrelated XAML hosts stay animated", NormalTextFieldsStayAnimated),
    ("IME fallback respects the switch and ends on dismissal", TextInputFallbackTransitions),
    ("Win+S search uses the native fallback", SearchPanelUsesFallback),
    ("Win+S fallback respects user settings and exit", SearchPanelFallbackTransitions),
    ("Only search-hosted WebViews get the search fallback", SearchHostedChildUsesFallback),
    ("Stacked Start context menu uses native fallback", StackedStartContextMenuUsesFallback),
    ("Classic taskbar menus survive Start dismissal", ClassicTaskbarMenuTransitions),
    ("Taskbar ownership stays scoped to Explorer classic popups", ClassicTaskbarMenuScope),
    ("Start menu children use their real shell host", StartMenuChildrenUseFallback),
    ("Explorer popup classification follows the current menu stack", ExplorerPopupStackTransitions),
    ("WinX host identity stays scoped to the popup", PopupHostIdentity),
    ("WinX XAML menu uses fallback above Start even if both are unlisted", XamlWinXStack),
    ("WinX XAML fallback excludes other apps", OtherXamlPopupsStayAnimated),
    ("Open With surfaces use native fallback", OpenWithSurfacesUseFallback),
    ("Custom cursors yield to native visuals", CustomCursorsYieldToNativeVisuals),
    ("Every known cursor state yields to Shell fallback", EveryCursorStateYieldsToShellFallback),
    ("System cursor size follows DPI", SystemCursorSizeFollowsDpi),
    ("Frame pacer sustains 144 Hz", FramePacerSustains144Hz),
    ("Frame pacer produces 120 of 144 frames", FramePacerProduces120Of144),
    ("Animation settings are clamped", AnimationSettingsAreClamped),
    ("Visual inertia builds without moving input", VisualInertiaBuilds),
    ("Typical motion produces visible drag", TypicalMotionProducesVisibleDrag),
    ("Visual inertia trails the hotspot", VisualInertiaTrailsHotspot),
    ("Anchored drag follows four directions", AnchoredDragFollowsFourDirections),
    ("Anchored drag keeps hotspot fixed", AnchoredDragKeepsHotspotFixed),
    ("Anchored drag remains restrained", AnchoredDragRemainsRestrained),
    ("Expanded inertia range exceeds legacy maximum", ExpandedInertiaRangeExceedsLegacyMaximum),
    ("Anchored drag rebounds after stopping", AnchoredDragReboundsAfterStop),
    ("Visual inertia returns to rest", VisualInertiaReturnsToRest),
    ("Visual inertia survives long frames", VisualInertiaSurvivesLongFrames),
    ("Legacy trail settings are ignored", LegacyTrailSettingsAreIgnored),
    ("Right-click color is safe", RightClickColorIsSafe),
    ("Legacy dot size migrates to larger default", LegacyDotSizeMigrates),
    ("Theme files round-trip settings", ThemeFilesRoundTrip),
    ("Theme import normalizes unsafe values", ThemeImportNormalizesValues),
    ("Unknown theme schema is rejected", UnknownThemeSchemaIsRejected),
    ("Spring converges", SpringConverges),
    ("Spring survives long frames", SpringSurvivesLongFrames),
    ("Anchored drag avoids collapse at 5x southeast travel", AnchoredDragAvoidsCollapseAtFiveX),
    ("Radial stretch is symmetric across four directions", RadialStretchIsSymmetricAcrossDirections),
    ("Elevated and fullscreen windows yield overlay", ElevatedAndFullscreenWindowsYieldOverlay),
    ("Taskmgr is classified as protected surface", TaskmgrIsProtectedSurface),
    ("Legacy settings preserve new safety defaults", LegacySettingsPreserveSafetyDefaults),
    ("Help state and middle button snapshot work", HelpStateAndMiddleButtonSnapshotWork),
    ("Spring snap toward target reduces overshoot", SpringSnapReducesOvershoot),
    ("Motion settles for idle sleep", MotionSettlesForIdleSleep),
    ("Theme codec preserves fullscreen and snap flags", ThemeCodecPreservesFullscreenAndSnapFlags),
    ("Preset reset preserves new global flags", PresetResetPreservesNewGlobalFlags),
    ("Anchored drag preserves geometry across all diagonals", AnchoredDragPreservesGeometryAcrossAllDiagonals),
    ("Radial stretch keeps center invariant", RadialStretchKeepsCenterInvariant),
    ("Help state renders in normal desktop and yields in shell", HelpStateRendersInNormalDesktopAndYieldsInShell),
    ("Spring snap handles uninitialized state", SpringSnapHandlesUninitializedState),
    ("Visual inertia settles after rebound", VisualInertiaSettlesAfterRebound),
    ("Legacy and invalid bindings use original animations", ButtonAnimationDefaults),
    ("Bindings survive preset switches and theme export", ButtonAnimationPersistence),
    ("Every button combination drives the assigned motions", ButtonAnimationCombinations),
    ("Shared motions wait for the final release", SharedAnimationRelease),
    ("Release energy is bounded and saved per preset", ReleaseEnergyIsPersisted),
    ("Release oscillates with decreasing peaks until idle", ReleaseOscillatesAndSettles),
    ("Spring energy and timing are frame independent", ReleaseEnergyAndTiming),
    ("Middle press contracts, holds and restores with bounce off", MiddleFeedbackWithoutBounce),
    ("Chords, rapid taps and visibility changes do not stack impulses", ClicksDoNotStack),
    ("Rebound stays on the pressed part and scales with displacement", ReboundTracksDeformation),
    ("A release cannot migrate across pointer shapes", ReleaseCannotChangeShapes),
    ("Cut arrow folds the corner on the pressed side", CutArrowMirrorsCornerMotion),
    ("Windows left folds only wings and right still tilts", WindowsWingsStayIndependent)
};

var failures = new List<string>();
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception exception)
    {
        failures.Add($"{test.Name}: {exception.Message}");
        Console.WriteLine($"FAIL {test.Name}: {exception.Message}");
    }
}

if (failures.Count > 0)
{
    Environment.ExitCode = 1;
    return;
}

Console.WriteLine($"PASS All {tests.Length} smoke tests");

static void SettingsAreClamped()
{
    var settings = new CursorSettings
    {
        RefreshRate = 1_000,
        FollowFrequency = -2,
        DampingRatio = 9,
        CursorSize = 10,
        StrokeWidth = 99
    }.Normalize();

    Assert(settings.RefreshRate == 240, "refresh rate");
    Assert(settings.FollowFrequency == 18, "follow frequency");
    Assert(settings.DampingRatio == 1, "damping ratio");
    Assert(settings.CursorSize == 3, "cursor size");
    Assert(settings.StrokeWidth == 4, "stroke width");
}

static void FollowSettingsMigration()
{
    foreach (var (raw, frequency, damping) in new[]
    {
        (2d, 18d, 1d), (18, 18, 1), (20, 18, 1), (21, 24, .86), (24, 24, .86),
        (26, 24, .86), (27.95, 28, .94), (28, 28, .94), (60, 28, .94), (double.NaN, 24, .86)
    })
    {
        var normalized = new CursorSettings { FollowFrequency = raw, DampingRatio = 2 }.Normalize();
        Assert(normalized.FollowFrequency == frequency && normalized.DampingRatio == damping, $"migration {raw}");
        Assert(normalized.Normalize() == normalized, $"stable normalization {raw}");
    }

    var theme = CursorThemeCodec.Deserialize("""
        {"schemaVersion":1,"name":"Legacy","settings":{"followFrequency":2,"dampingRatio":0.2}}
        """).Settings;
    Assert(theme.FollowFrequency == 18 && theme.DampingRatio == 1, "legacy theme bypassed profile");
}

static void FollowProfilesConverge()
{
    foreach (var profile in new[] { FollowProfile.Soft, FollowProfile.Balanced, FollowProfile.Responsive })
    for (var hz = 30; hz <= 240; hz++)
    {
        var spring = new SpringMotion();
        spring.Reset(Vector2.Zero);
        for (var frame = 1; frame <= 2 * hz; frame++)
        {
            var target = frame < hz / 2 ? new Vector2(2000 * frame / hz, -120)
                : frame < hz ? new Vector2(-1800, 400) : Vector2.Zero;
            var dt = frame == hz / 2 ? .12f : 1f / hz;
            var point = spring.Step(target, dt, (float)profile.Frequency, (float)profile.Damping);
            Assert(point.Length() < 2400, $"unstable motion at {hz} Hz for {profile}");
        }

        Assert(spring.IsSettled(Vector2.Zero), $"did not settle at {hz} Hz for {profile}");
    }
}

static void FollowProfilesPersist()
{
    var settings = PresetCatalog.Create(CursorPreset.NeonTrail) with { FollowFrequency = 28 };
    var profiles = new PresetProfiles(settings);
    var dot = profiles.Get(CursorPreset.SoftDot, settings);
    Assert(dot.FollowFrequency == 18 && dot.DampingRatio == 1, "separate dot profile");
    var saved = profiles.Get(CursorPreset.NeonTrail, dot);
    Assert(saved.FollowFrequency == 28 && saved.DampingRatio == .94, "responsive profile");
    var imported = CursorThemeCodec.Deserialize(CursorThemeCodec.Serialize(saved, "fast")).Settings;
    Assert(imported == saved, "theme round trip");
    Assert(profiles.Reset(CursorPreset.NeonTrail, saved).FollowFrequency == 24, "balanced reset");
}

static void StaticPointerPolicy()
{
    var settings = new CursorSettings();
    bool Static(bool enabled = true, bool shell = false, bool fullscreen = false) =>
        CursorVisibilityPolicy.ShouldUseStaticTheme(settings, enabled, false, shell, false, fullscreen);
    Assert(!Static(), "desktop");
    Assert(Static(false) && Static(fullscreen: true) && Static(shell: true), "static fallback");
    Assert(Static(shell: true, fullscreen: true), "fullscreen shell overlap");
    settings = settings with { PauseInFullscreen = false };
    Assert(!Static(fullscreen: true) && Static(shell: true, fullscreen: true), "separate shell preference");
    settings = settings with { ShellCursorFallback = false };
    Assert(!Static(shell: true) && Static(false), "manual pause still uses the theme");
    settings = settings with { HideNativeCursor = false };
    Assert(!Static(false, true, true), "respect native cursor opt-out");
}

static void PointerColorModes()
{
    var colors = new CursorColors("#8070F6D2", "#0A0F14");
    var inverted = colors.Transform(CursorColorMode.Inverted);
    Assert(inverted == new CursorColors("#808F092D", "#F5F0EB"), "RGB complement preserves alpha");
    Assert(inverted.Transform(CursorColorMode.Inverted) == colors, "double inversion");
    var swapped = colors.Transform(CursorColorMode.Swapped);
    Assert(swapped == new CursorColors("#0A0F14", "#8070F6D2"), "fill and outline swap");
    Assert(swapped.Transform(CursorColorMode.Swapped) == colors, "double swap");
    Assert(colors.Transform(CursorColorMode.BlackOnWhite) == new CursorColors("#000000", "#FFFFFF"), "black fill");
    Assert(colors.Transform(CursorColorMode.WhiteOnBlack) == new CursorColors("#FFFFFF", "#000000"), "white fill");
}

static void PointerColorPersistence()
{
    var settings = new CursorSettings
    {
        AccentColor = "#FFEEDD", OutlineColor = "#80462412", RightClickColor = "#F3B440",
        ColorMode = CursorColorMode.BlackOnWhite
    }.Normalize();
    var restored = CursorThemeCodec.Deserialize(CursorThemeCodec.Serialize(settings)).Settings;
    Assert(restored == settings, "mode, raw palette and click color round trip");
    var profiles = new PresetProfiles(restored);
    var other = profiles.Get(CursorPreset.SoftDot, restored);
    Assert(other.OutlineColor == CursorColors.DefaultOutline && other.ColorMode == CursorColorMode.Original,
        "per-preset color settings");
    Assert(profiles.Get(settings.Preset, other) == settings, "palette restored on return");
    Assert(CursorColors.Resolve(settings with { ColorMode = CursorColorMode.Original }) ==
        new CursorColors(settings.AccentColor, settings.OutlineColor), "monochrome retains original colors");
    var reset = profiles.Reset(settings.Preset, settings);
    Assert(reset.ColorMode == CursorColorMode.Original && reset.OutlineColor == CursorColors.DefaultOutline,
        "reset current preset palette");
}

static void PointerColorMigration()
{
    var old = CursorThemeCodec.Deserialize("""{"settings":{"accentColor":"#ABABAB"}}""").Settings;
    Assert(CursorColors.Resolve(old) == new CursorColors("#ABABAB", "#E10A0F14"), "legacy appearance");
    var invalid = new CursorSettings { OutlineColor = null!, ColorMode = (CursorColorMode)999 }.Normalize();
    Assert(invalid.OutlineColor == CursorColors.DefaultOutline &&
        invalid.ColorMode == CursorColorMode.Original, "invalid settings");
    var invisible = new CursorSettings { AccentColor = "#00ABCDEF", OutlineColor = "#00000000" }.Normalize();
    Assert(invisible.OutlineColor == CursorColors.DefaultOutline, "visible fallback");
}

static void InvalidColorUsesFallback()
{
    var settings = new CursorSettings { AccentColor = "turquoise" }.Normalize();
    Assert(settings.AccentColor == "#70F6D2", "accent fallback");
}

static void LinkStyleDefaultsToCircle()
{
    var settings = new CursorSettings().Normalize();
    Assert(settings.LinkStyle == LinkCursorStyle.Circle, "link style");
}

static void HandLinkStyleIsPreserved()
{
    var settings = new CursorSettings
    {
        LinkStyle = LinkCursorStyle.Hand
    }.Normalize();
    Assert(settings.LinkStyle == LinkCursorStyle.Hand, "hand link style preserved");

    var invalid = new CursorSettings
    {
        LinkStyle = (LinkCursorStyle)999
    }.Normalize();
    Assert(invalid.LinkStyle == LinkCursorStyle.Circle, "invalid link style falls back to circle");
}

static void PresetProfilesRememberLinkStyle()
{
    var active = PresetCatalog.Create(CursorPreset.VibeMinimal);
    var profiles = new PresetProfiles(active);
    profiles.Remember(PresetCatalog.Create(CursorPreset.SoftDot) with
    {
        LinkStyle = LinkCursorStyle.Hand
    });

    var restored = profiles.Get(CursorPreset.SoftDot, active);
    Assert(restored.LinkStyle == LinkCursorStyle.Hand, "preset remembers hand link style");
}

static void GameBarRouting()
{
    foreach (var host in new[] { "GameBar", "gamebar", "XboxGameBar" })
    {
        Assert(ProtectedShellClassifier.IsProtectedSurface(host, "Widget", "Windows.UI.Core.CoreWindow"), host);
        Assert(ProtectedShellClassifier.IsProtectedSurface("msedgewebview2", "InputSite", "Root",
            rootProcessName: host), "Game Bar web child");
        Assert(ProtectedShellClassifier.IsSystemOverlay(host, "Overlay"), "foreground game bar");
    }
    foreach (var other in new[] { "GameBarFTServer", "GameBarHelper", "Xbox", "GameOverlayUI", "Game" })
    {
        Assert(!ProtectedShellClassifier.IsProtectedSurface(other, "Widget", "Windows.UI.Core.CoreWindow"), other);
        Assert(!ProtectedShellClassifier.IsSystemOverlay(other, "Overlay"), "unrelated foreground");
    }
}

static void SwitcherRouting()
{
    const string island = "XamlExplorerHostIslandWindow";
    foreach (var hostClass in new[] { island, "Windows.UI.Composition.DesktopWindowContentBridge", "Windows.UI.Core.CoreWindow" })
    {
        Assert(ProtectedShellClassifier.IsTaskView("explorer", hostClass, true) &&
            !ProtectedShellClassifier.IsTaskView("explorer", hostClass, false) &&
            !ProtectedShellClassifier.IsTaskView("browser", hostClass, true), "fullscreen Shell task view hosts");
    }
    Assert(ProtectedShellClassifier.IsTaskView("explorer", "MultitaskingViewFrame", false) &&
        !ProtectedShellClassifier.IsTaskView("explorer", "TaskSwitcherWnd", true), "separate task view and Alt+Tab");
    Assert(ProtectedShellClassifier.IsSystemOverlay("explorer", island, true), "Windows 11 Alt+Tab island");
    Assert(!ProtectedShellClassifier.IsSystemOverlay("explorer", island, false), "small flyout stays local");
    Assert(!ProtectedShellClassifier.IsSystemOverlay("Game", island, true), "unrelated fullscreen application");
    Assert(!ProtectedShellClassifier.IsSystemOverlay(null, island, true), "unknown fullscreen owner");
    foreach (var cls in new[] { "MultitaskingViewFrame", "TaskSwitcherWnd" })
    {
        Assert(ProtectedShellClassifier.IsSystemOverlay(null, cls), "system switcher class");
        Assert(ProtectedShellClassifier.IsProtectedSurface("Widget", "Child", cls, rootProcessName: "explorer"),
            "hosted task switcher");
    }
    foreach (var host in new[] { "SearchUI", "SearchApp", "SearchHost", "StartMenuExperienceHost" })
    {
        Assert(ProtectedShellClassifier.IsProtectedSurface(host, "InputSite", "View"), host);
        Assert(ProtectedShellClassifier.IsProtectedSurface("Widget", "InputSite", "View", rootProcessName: host),
            "hosted search");
        Assert(!ProtectedShellClassifier.IsSystemOverlay(host, "View"), "not desktop-wide");
    }
    Assert(!ProtectedShellClassifier.IsProtectedSurface("Widget", "Child", "CabinetWClass",
        rootProcessName: "explorer"), "ordinary Explorer");
}

static void ShellAnimationGates()
{
    var s = new CursorSettings();
    bool Animated(bool running = true, bool secure = false, bool shell = true,
        bool elevated = false, bool fullscreen = false) =>
        CursorVisibilityPolicy.ShouldAnimateShell(s, running, secure, shell, elevated, fullscreen);
    Assert(Animated(), "enabled shell motion");
    Assert(Animated(elevated: true) && Animated(shell: false, elevated: true), "native elevated frames");
    Assert(!Animated(false) && !Animated(secure: true) && !Animated(shell: false) &&
        !Animated(elevated: true, fullscreen: true) && !Animated(fullscreen: true), "yield");
    s = s with { ShellCursorAnimation = false };
    Assert(!Animated() && CursorVisibilityPolicy.ShouldUseStaticTheme(s, true, false, true, false, false),
        "disable motion without losing fallback");
    s = s with { ShellCursorAnimation = true, ShellCursorFallback = false };
    Assert(!Animated() && !Animated(shell: false, elevated: true), "fallback disabled");
    s = s with { ShellCursorFallback = true, HideNativeCursor = false };
    Assert(!Animated(), "preserve native scheme");
}

static void ElevatedClientRouting()
{
    var s = new CursorSettings();
    foreach (var client in new[] { "browser", "WeGame", "LeagueClientUx", "LeagueClientUxRender",
                 "LeagueClient", "League of Legends Helper" })
        Assert(!CursorVisibilityPolicy.IsMatchWindow(client, "Chrome_WidgetWin_1"), client);
    Assert(CursorVisibilityPolicy.IsMatchWindow("league OF legends", "Child") &&
        CursorVisibilityPolicy.IsMatchWindow(null, "RiotWindowClass"), "windowed match");
    foreach (bool shell in new[] { false, true })
    foreach (bool elevated in new[] { false, true })
    {
        const bool block = true;
        Assert(CursorVisibilityPolicy.ShouldUseStaticTheme(s, true, false, shell, elevated, false, block) &&
            !CursorVisibilityPolicy.ShouldAnimateShell(s, true, false, shell, elevated, false, block) &&
            !CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Arrow, true, shell, elevated, false, block),
            "security or match wins over ordinary and elevated windows");
    }
    foreach (var options in new[] { s, s with { ShellCursorAnimation = false },
                 s with { ShellCursorFallback = false }, s with { PauseInFullscreen = false } })
    {
        Assert(CursorVisibilityPolicy.ShouldUseStaticTheme(options, true, false, false, true, false),
            "elevated window keeps a visible native image");
        Assert(CursorVisibilityPolicy.ShouldAnimateShell(options, true, false, false, true, false) ==
            (options.ShellCursorFallback && options.ShellCursorAnimation), "user preferences");
        Assert(!CursorVisibilityPolicy.ShouldAnimateShell(options, false, false, false, true, false) &&
            !CursorVisibilityPolicy.ShouldAnimateShell(options, true, true, false, true, false) &&
            !CursorVisibilityPolicy.ShouldAnimateShell(options, true, false, false, true, false, true),
            "paused, secure or in a match");
    }
    Assert(!CursorVisibilityPolicy.ShouldAnimateShell(s with { HideNativeCursor = false },
        true, false, false, true, false), "opt out of native cursor replacement");
}

static void ShellAnimationPreferences()
{
    var s = new CursorSettings { ShellCursorAnimation = false };
    var profiles = new PresetProfiles(s);
    Assert(!profiles.Get(CursorPreset.SoftDot, s).ShellCursorAnimation, "switch preset");
    Assert(!profiles.Reset(CursorPreset.WindowsClassic, s).ShellCursorAnimation, "reset preset");
}

static void ShellFallbackIsEnabledByDefault()
{
    var settings = new CursorSettings().Normalize();
    Assert(settings.ShellCursorFallback, "shell fallback");
}

static void AutoStartIsOptIn()
{
    var settings = new CursorSettings().Normalize();
    Assert(!settings.AutoStart, "auto start default");
}

static void NativeCursorHidingIsEnabledByDefault()
{
    var settings = new CursorSettings().Normalize();
    Assert(settings.HideNativeCursor, "native cursor hiding");
}

static void PresetsHaveDistinctBehavior()
{
    var minimal = PresetCatalog.Create(CursorPreset.VibeMinimal);
    var neon = PresetCatalog.Create(CursorPreset.NeonTrail);
    var dot = PresetCatalog.Create(CursorPreset.SoftDot);
    var windows = PresetCatalog.Create(CursorPreset.WindowsClassic);

    Assert(minimal.AccentColor != neon.AccentColor, "preset color");
    Assert(
        neon.VelocityStretchStrength != minimal.VelocityStretchStrength,
        "preset inertia");
    Assert(dot.BaseStyle == CursorBaseStyle.Dot, "soft dot style");
    Assert(
        windows.BaseStyle == CursorBaseStyle.WindowsArrow,
        "Windows classic style");
}

static void StageFourPresetsUseMinimalShapes()
{
    var minimal = PresetCatalog.Create(CursorPreset.VibeMinimal);
    var cut = PresetCatalog.Create(CursorPreset.NeonTrail);
    var dot = PresetCatalog.Create(CursorPreset.SoftDot);
    var windows = PresetCatalog.Create(CursorPreset.WindowsClassic);

    Assert(minimal.BaseStyle == CursorBaseStyle.Chevron, "V base style");
    Assert(cut.BaseStyle == CursorBaseStyle.CutArrow, "cut arrow style");
    Assert(dot.BaseStyle == CursorBaseStyle.Dot, "dot base style");
    Assert(minimal.GlowStrength == 0, "V glow");
    Assert(dot.GlowStrength == 0, "dot glow");
    Assert(minimal.RefreshRate == 144, "V refresh rate");
    Assert(cut.RefreshRate == 144, "cut refresh rate");
    Assert(dot.RefreshRate == 144, "dot refresh rate");
    Assert(windows.RefreshRate == 144, "Windows refresh rate");
    Assert(minimal.VelocityStretchStrength > 0, "V inertia");
    Assert(cut.VelocityStretchStrength > 0, "cut inertia");
    Assert(dot.VelocityStretchStrength > 0, "dot inertia");
    Assert(windows.VelocityStretchStrength > 0, "Windows inertia");
}

static void PresetProfilesRememberValues()
{
    var active = PresetCatalog.Create(CursorPreset.VibeMinimal);
    var profiles = new PresetProfiles(active);
    profiles.Remember(PresetCatalog.Create(CursorPreset.SoftDot) with
    {
        CursorSize = 1.37,
        InertiaSpeed = 17
    });

    var restored = profiles.Get(CursorPreset.SoftDot, active);
    Assert(
        Math.Abs(restored.CursorSize - 1.37) < 0.0001,
        "remembered cursor size");
    Assert(
        Math.Abs(restored.InertiaSpeed - 17) < 0.0001,
        "remembered inertia speed");
}

static void PresetProfilesRoundTrip()
{
    var active = PresetCatalog.Create(CursorPreset.VibeMinimal);
    var profiles = new PresetProfiles(active);
    profiles.Remember(PresetCatalog.Create(CursorPreset.WindowsClassic) with
    {
        StrokeWidth = 3.1,
        AccentColor = "#80B8FF"
    });
    var json = System.Text.Json.JsonSerializer.Serialize(
        profiles.Snapshot());
    var restoredDictionary =
        System.Text.Json.JsonSerializer.Deserialize<
            Dictionary<CursorPreset, CursorSettings>>(json)
        ?? throw new InvalidOperationException(
            "Unable to deserialize preset profiles.");
    var restored = new PresetProfiles(active, restoredDictionary)
        .Get(CursorPreset.WindowsClassic, active);

    Assert(
        Math.Abs(restored.StrokeWidth - 3.1) < 0.0001,
        "profile stroke width round-trip");
    Assert(
        restored.AccentColor == "#80B8FF",
        "profile color round-trip");
}

static void PresetResetPreservesGlobals()
{
    var global = PresetCatalog.Create(CursorPreset.VibeMinimal) with
    {
        HideNativeCursor = false,
        ShellCursorFallback = false,
        AutoStart = true,
        ShowDiagnostics = true
    };
    var profiles = new PresetProfiles(global);
    profiles.Remember(PresetCatalog.Create(CursorPreset.NeonTrail) with
    {
        CursorSize = 2.2
    });

    var reset = profiles.Reset(CursorPreset.NeonTrail, global);
    var expected = PresetCatalog.Create(CursorPreset.NeonTrail);
    Assert(
        Math.Abs(reset.CursorSize - expected.CursorSize) < 0.0001,
        "reset preset cursor size");
    Assert(!reset.HideNativeCursor, "global native cursor setting");
    Assert(!reset.ShellCursorFallback, "global shell fallback setting");
    Assert(reset.AutoStart, "global auto start setting");
    Assert(reset.ShowDiagnostics, "global diagnostics setting");
}

static void TaskbarClassifierCoversPreviews()
{
    Assert(
        ProtectedShellClassifier.IsTaskbarSurface(
            "explorer",
            "MSTaskListWClass",
            "Shell_TrayWnd"),
        "primary taskbar");
    Assert(
        ProtectedShellClassifier.IsTaskbarSurface(
            "explorer",
            "TaskListThumbnailWnd",
            "TaskListThumbnailWnd"),
        "classic thumbnail preview");
    Assert(
        ProtectedShellClassifier.IsTaskbarSurface(
            "explorer",
            "Windows.UI.Composition.DesktopWindowContentBridge",
            "XamlExplorerHostIslandWindow"),
        "Windows 11 XAML preview");
    Assert(
        ProtectedShellClassifier.IsTaskbarSurface(
            "ShellExperienceHost",
            "Windows.UI.Core.CoreWindow",
            "Windows.UI.Core.CoreWindow"),
        "Shell Experience flyout");
    Assert(
        !ProtectedShellClassifier.IsTaskbarSurface(
            "explorer",
            "DirectUIHWND",
            "CabinetWClass"),
        "file explorer window is not taskbar");
    Assert(
        !ProtectedShellClassifier.IsTaskbarSurface(
            "chrome",
            "TaskListThumbnailWnd",
            "Chrome_WidgetWin_1"),
        "non-shell lookalike is not taskbar");
}

static void QuickSettingsSurfacesUseFallback()
{
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "ShellHost",
            "Windows.UI.Composition.DesktopWindowContentBridge",
            "ControlCenterWindow"),
        "Windows 11 Quick Settings bridge");
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "ShellHost",
            "ControlCenterWindow",
            "ControlCenterWindow"),
        "Windows 11 Quick Settings root");
    Assert(
        !ProtectedShellClassifier.IsProtectedSurface(
            "ThirdPartyApp",
            "ControlCenterWindow",
            "ControlCenterWindow"),
        "non-shell control center lookalike");
}

static void TextInputPanelsUseFallback()
{
    const string host = "Windows.UI.Core.CoreWindow";
    const string bridge = "Windows.UI.Composition.DesktopWindowContentBridge";
    foreach (var name in new[] { "TextInputHost", "textinputhost", "ChsIME", "ChtIME",
        "WindowsInternal.ComposableShell.Experiences.TextInput.InputApp" })
    {
        Assert(ProtectedShellClassifier.IsProtectedSurface(name, host, host), $"input root: {name}");
        Assert(ProtectedShellClassifier.IsProtectedSurface(name, bridge, host), $"input child: {name}");
        Assert(ProtectedShellClassifier.IsProtectedSurface("Widget", bridge, host, rootProcessName: name),
            $"cross-process input child: {name}");
    }
    foreach (var cls in new[] { "Microsoft.IME.CandidateWindow.View",
        "Microsoft.IME.UIManager.CandidateWindow.Host", "MSCandUIWindow_Candidate" })
    {
        Assert(ProtectedShellClassifier.IsProtectedSurface("", cls, cls), "candidate with no process metadata");
        Assert(ProtectedShellClassifier.IsProtectedSurface("Editor", "Child", cls), "candidate root");
        Assert(ProtectedShellClassifier.IsProtectedSurface("Editor", cls, "AppWindow"), "candidate child");
    }
}

static void NormalTextFieldsStayAnimated()
{
    foreach (var app in new[] { "TextInputHostHelper", "MyChsIME", "notepad", "ctfmon", "msedgewebview2" })
    {
        Assert(!ProtectedShellClassifier.IsProtectedSurface(app,
            "Windows.UI.Composition.DesktopWindowContentBridge", "Windows.UI.Core.CoreWindow"),
            $"ordinary XAML window: {app}");
        Assert(!ProtectedShellClassifier.IsProtectedSurface(app, "Edit", "Editor"),
            $"ordinary editor: {app}");
    }
    foreach (var cls in new[] { "IME", "MSCTFIME UI", "CandidateWindow", "InputSite",
        "Microsoft.IME.CandidateWindow.ViewModel", "MyMSCandUI" })
        Assert(!ProtectedShellClassifier.IsProtectedSurface("Editor", cls, cls),
            $"generic or unrelated IME class: {cls}");
}

static void TextInputFallbackTransitions()
{
    foreach (var enabled in new[] { true, false })
    {
        var settings = new CursorSettings { ShellCursorFallback = enabled };
        foreach (var inside in new[] { false, true, true, false })
        {
            var hit = inside
                ? ProtectedShellClassifier.IsProtectedSurface("TextInputHost", "InputSite", "Windows.UI.Core.CoreWindow")
                : ProtectedShellClassifier.IsProtectedSurface("Editor", "Edit", "AppWindow");
            bool useStatic = CursorVisibilityPolicy.ShouldUseStaticTheme(settings, true, false, hit, false, false);
            Assert(useStatic == (inside && enabled), "static theme only over the enabled panel");
            foreach (var state in new[] { CursorState.Text, CursorState.Arrow, CursorState.Link })
                Assert(CursorVisibilityPolicy.ShouldRenderOverlay(state, enabled, hit) == !useStatic,
                    $"one visible pointer during IME entry and exit: {state}");
        }
    }
}

static void SearchPanelUsesFallback()
{
    const string bridge = "Windows.UI.Composition.DesktopWindowContentBridge";
    const string root = "Windows.UI.Core.CoreWindow";
    Assert(
        ProtectedShellClassifier.IsProtectedSurface("SearchHost", root, root),
        "Win+S search root");
    Assert(
        ProtectedShellClassifier.IsProtectedSurface("searchhost", bridge, root),
        "Win+S XAML child with case-insensitive host name");
    Assert(
        !ProtectedShellClassifier.IsProtectedSurface("MySearchHost", bridge, root),
        "a similar name and the same window classes are insufficient");
}

static void SearchHostedChildUsesFallback()
{
    static bool Classify(string rootProcessName) =>
        ProtectedShellClassifier.IsProtectedSurface(
            "msedgewebview2",
            "Chrome_RenderWidgetHostHWND",
            "Windows.UI.Core.CoreWindow",
            rootProcessName: rootProcessName);

    Assert(Classify("SearchHost"), "search results inside Windows Search");
    Assert(!Classify("msedge"), "ordinary browser content");
    Assert(!Classify("MySearchHost"), "unrelated root with similar name");
}

static void SearchPanelFallbackTransitions()
{
    var search = ProtectedShellClassifier.IsProtectedSurface(
        "SearchHost", "SearchBox", "SearchPanel");
    var desktop = ProtectedShellClassifier.IsProtectedSurface(
        "explorer", "DirectUIHWND", "CabinetWClass");
    foreach (var state in new[] { CursorState.Arrow, CursorState.Text, CursorState.Link })
    {
        Assert(
            !CursorVisibilityPolicy.ShouldRenderOverlay(state, true, search),
            $"{state} yields while over Windows Search");
        Assert(
            CursorVisibilityPolicy.ShouldRenderOverlay(state, false, search),
            $"{state} stays animated when Shell fallback is disabled");
        Assert(
            CursorVisibilityPolicy.ShouldRenderOverlay(state, true, desktop),
            $"{state} resumes outside Windows Search");
    }
}

static void TaskSwitcherSurfacesUseFallback()
{
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "explorer",
            "MultitaskingViewFrame",
            "MultitaskingViewFrame"),
        "classic Ctrl+Alt+Tab switcher");
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "explorer",
            "TaskSwitcherWnd",
            "TaskSwitcherWnd"),
        "legacy task switcher");
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "explorer",
            "Windows.UI.Composition.DesktopWindowContentBridge",
            "XamlExplorerHostIslandWindow"),
        "Windows 11 XAML task switcher");
}

static void ClassicTaskbarMenuTransitions()
{
    const string menu = "#32768";
    Assert(ProtectedShellClassifier.IsTaskbarRoot("Shell_TrayWnd") &&
        ProtectedShellClassifier.IsTaskbarRoot("Shell_SecondaryTrayWnd") &&
        !ProtectedShellClassifier.IsTaskbarRoot("CabinetWClass"), "only primary and secondary trays");

    foreach (var enabled in new[] { true, false })
    {
        var settings = new CursorSettings { ShellCursorFallback = enabled };
        var start = ProtectedShellClassifier.IsProtectedSurface("StartMenuExperienceHost", "Panel", "Panel");
        var tray = ProtectedShellClassifier.IsProtectedSurface("explorer", "ReBarWindow32", "Shell_TrayWnd");
        var popup = ProtectedShellClassifier.IsProtectedSurface("explorer", menu, menu, taskbarMenu: true);
        var child = ProtectedShellClassifier.IsProtectedSurface("Widget", "Child", menu,
            rootProcessName: "EXPLORER", taskbarMenu: true);
        var normal = ProtectedShellClassifier.IsProtectedSurface("explorer", "DirectUIHWND", "CabinetWClass");
        foreach (var hit in new[] { start, tray, popup, child, popup, tray })
        {
            var useStatic = CursorVisibilityPolicy.ShouldUseStaticTheme(settings, true, false, hit, false, false);
            Assert(useStatic == enabled, "keep the themed pointer through the menu transition");
            Assert(CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Arrow, enabled, hit) == !useStatic,
                "draw exactly one pointer while the menu is open");
        }
        Assert(!normal && CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Arrow, enabled, normal),
            "resume animation after leaving the tray menu");
    }
}

static void ClassicTaskbarMenuScope()
{
    const string menu = "#32768";
    Assert(!ProtectedShellClassifier.IsProtectedSurface("explorer", menu, menu),
        "ordinary Explorer context menu");
    Assert(!ProtectedShellClassifier.IsProtectedSurface("Other", menu, menu, taskbarMenu: true),
        "third-party menus cannot inherit the taskbar hint");
    Assert(!ProtectedShellClassifier.IsProtectedSurface("Widget", menu, "CabinetWClass",
        rootProcessName: "explorer", taskbarMenu: true), "the matching menu class must belong to Explorer");
    Assert(!ProtectedShellClassifier.IsProtectedSurface("explorer", "Child", menu,
        rootProcessName: "Other", taskbarMenu: true), "an unrelated root cannot borrow the child's PID");
    Assert(!ProtectedShellClassifier.IsProtectedSurface("explorer", "Xaml_WindowedPopupClass",
        "Xaml_WindowedPopupClass", taskbarMenu: true), "standalone Win+X keeps its existing behavior");
}

static void StackedStartContextMenuUsesFallback()
{
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "explorer",
            "#32768",
            "#32768",
            startMenuVisible: true),
        "Start and Explorer popup are stacked");
    Assert(
        !ProtectedShellClassifier.IsProtectedSurface(
            "explorer",
            "#32768",
            "#32768",
            startMenuVisible: false),
        "standalone Start context menu");
    Assert(
        !ProtectedShellClassifier.IsProtectedSurface(
            "ThirdPartyApp",
            "#32768",
            "#32768",
            startMenuVisible: true),
        "third-party popup menu");
    Assert(
        !ProtectedShellClassifier.IsProtectedSurface(
            "explorer",
            "#32770",
            "#32770",
            startMenuVisible: true),
        "unrelated Explorer dialog");
}

static void StartMenuChildrenUseFallback()
{
    static bool Classify(string root) =>
        ProtectedShellClassifier.IsProtectedSurface(
            "SomeChildProcess",
            "Windows.UI.Composition.DesktopWindowContentBridge",
            "Windows.UI.Core.CoreWindow",
            rootProcessName: root);

    Assert(Classify("StartMenuExperienceHost"), "Start-hosted child window");
    Assert(!Classify("OtherStartMenuExperienceHost"), "ordinary child window");
    Assert(ProtectedShellClassifier.IsProtectedSurface(
        "StartMenuExperienceHost", "Panel", "Panel"), "Start host itself");
}

static void XamlWinXStack()
{
    const string menu = "Xaml_WindowedPopupClass";
    Assert(ProtectedShellClassifier.IsExplorerPopup("explorer", menu, menu),
        "Explorer XAML popups need periodic rechecks");
    Assert(!ProtectedShellClassifier.IsProtectedSurface("explorer", menu, menu),
        "ordinary Win+X keeps animation");
    Assert(ProtectedShellClassifier.IsProtectedSurface(
        "explorer", menu, menu, startMenuVisible: true), "both menus enumerated");
    Assert(ProtectedShellClassifier.IsProtectedSurface(
        "explorer", menu, menu, startMenuVisible: false, popupOutsideDesktop: true),
        "observed Win+X hit with no matching desktop popup or visible Start host");
    Assert(ProtectedShellClassifier.IsProtectedSurface(
        "Widget", "InputSite", menu, rootProcessName: "explorer", popupOutsideDesktop: true),
        "hosted child of a stacked Explorer menu");
}

static void OtherXamlPopupsStayAnimated()
{
    const string menu = "Xaml_WindowedPopupClass";
    Assert(!ProtectedShellClassifier.IsProtectedSurface(
        "ThirdParty", menu, menu, startMenuVisible: true, popupOutsideDesktop: true),
        "matching window class from another app");
    Assert(!ProtectedShellClassifier.IsProtectedSurface(
        "explorer", "DirectUIHWND", "CabinetWClass", popupOutsideDesktop: true),
        "unrelated Explorer window");
    Assert(!ProtectedShellClassifier.IsProtectedSurface(
        "explorer", "#32768", "#32768", popupOutsideDesktop: true),
        "unlisted classic menus need evidence of Start or the taskbar");
}

static void PopupHostIdentity()
{
    Assert(ProtectedShellClassifier.IsProtectedSurface(
        "OtherProcess", "Child", "#32768", true, "explorer"),
        "child inside Explorer popup");
    Assert(!ProtectedShellClassifier.IsProtectedSurface(
        "OtherProcess", "#32768", "CabinetWClass", true, "explorer"),
        "a third-party popup does not inherit Explorer identity");
    Assert(!ProtectedShellClassifier.IsProtectedSurface(
        "explorer", "MenuChild", "#32768", true, "OtherProcess"),
        "a third-party root does not inherit the child identity");
}

static void ExplorerPopupStackTransitions()
{
    foreach (bool visible in new[] { false, true, true, false })
    {
        var hit = ProtectedShellClassifier.IsProtectedSurface(
            "EXPLORER", "MenuChild", "#32768", startMenuVisible: visible);
        Assert(hit == visible, "only the stacked popup gets fallback");
        Assert(CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Arrow, true, hit)
            == !visible, "resume animation after closing Start");
        Assert(CursorVisibilityPolicy.ShouldRenderOverlay(CursorState.Arrow, false, hit),
            "honor disabled Shell fallback");
    }
}

static void OpenWithSurfacesUseFallback()
{
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "OpenWith",
            "Windows.UI.Core.CoreWindow",
            "ApplicationFrameWindow"),
        "Windows 11 Open With process");
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "OpenWithHost",
            "ApplicationFrameWindow",
            "ApplicationFrameWindow"),
        "legacy Open With host");
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "explorer",
            "OpenWithDialog",
            "#32770"),
        "Explorer-hosted Open With dialog");
}

static void CustomCursorsYieldToNativeVisuals()
{
    Assert(
        !CursorVisibilityPolicy.ShouldRenderOverlay(
            CursorState.Unknown,
            shellFallbackEnabled: true,
            pointerOverProtectedShell: false),
        "unknown custom cursor");
    Assert(
        !CursorVisibilityPolicy.ShouldRenderOverlay(
            CursorState.Arrow,
            shellFallbackEnabled: true,
            pointerOverProtectedShell: true),
        "protected shell");
    Assert(
        CursorVisibilityPolicy.ShouldRenderOverlay(
            CursorState.Arrow,
            shellFallbackEnabled: true,
            pointerOverProtectedShell: false),
        "normal arrow");
}

static void EveryCursorStateYieldsToShellFallback()
{
    foreach (var state in Enum.GetValues<CursorState>())
    {
        if (state == CursorState.Unknown)
        {
            continue;
        }

        Assert(
            !CursorVisibilityPolicy.ShouldRenderOverlay(
                state,
                shellFallbackEnabled: true,
                pointerOverProtectedShell: true),
            $"{state} yields to native Shell fallback");
    }
}

static void SystemCursorSizeFollowsDpi()
{
    Assert(
        SystemCursorScale.ResolveCanvasSize(1, 96) == 32,
        "100 percent UI scale");
    Assert(
        SystemCursorScale.ResolveCanvasSize(1, 144) == 48,
        "150 percent UI scale");
    Assert(
        SystemCursorScale.ResolveCanvasSize(0.5, 144) == 24,
        "small cursor at 150 percent");
    Assert(
        SystemCursorScale.ResolveCanvasSize(3, 192) == 192,
        "large cursor at 200 percent");
}

static void TimerDeadlines()
{
    var pacer = new FramePacer();
    foreach (var hz in new[] { 30, 60, 90, 120, 144, 165, 240 })
    {
        int frames = 0, wakes = 0;
        for (int ms = 0; ms < 10000; ms += pacer.NextDelayMilliseconds(1000))
        {
            if (pacer.ShouldRender(ms, 1000, hz)) frames++;
            wakes++;
        }
        Assert(Math.Abs(frames - 10 * hz) <= 1 && wakes <= 12 * hz, $"pacing {hz}: {frames}/{wakes}");
        Assert(pacer.ShouldRender(13000, 1000, hz) && !pacer.ShouldRender(13001, 1000, hz), "stall");
        pacer.Reset();
        Assert(pacer.ShouldRender(13001, 1000, hz), "wake");
    }
}

static void ShellPacing()
{
    const int hz = 144;
    long frequency = System.Diagnostics.Stopwatch.Frequency;
    var budget = new ShellFrameBudget();
    foreach (var (rate, expected) in new[] { (60,60), (120,60), (144,72), (165,83), (240,80) })
    foreach (var helper in new[] { true, false })
    {
        var settings = new CursorSettings { RefreshRate = rate };
        budget.Reset();
        int drawn = Enumerable.Range(0, rate).Count(i => budget.Due(i * frequency / rate, settings, helper));
        Assert(drawn == (helper ? rate : expected), $"menu pacing {rate}/{helper}: {drawn}");
    }
    budget.Reset();
    var profile = new CursorSettings { RefreshRate = hz };
    bool Due(int frame) => budget.Due(frame * frequency / hz, profile, true);
    for (int i = 0; i < 6; i++)
    {
        Assert(Due(i), "single expensive frame must not trigger throttle");
        budget.Record(frequency / 250);
    }
    for (int i = 6; i < 30; i++)
    {
        bool due = Due(i);
        Assert(due == (i % 2 == 1), $"sustained work throttle {i}");
        if (due) budget.Record(frequency / 5000);
    }
    Assert(Due(30) && Due(31), "recovery");
}

static void LowPowerRates()
{
    var saved = new CursorSettings { RefreshRate = 165, LowPowerMode = true };
    var low = PresetProfiles.ApplyGlobalSettings(new CursorSettings { RefreshRate = 144 }, saved);
    Assert(low.EffectiveRefreshRate == 60 && low.RefreshRate == 144, "per-profile requested rate");
    Assert((low with { RefreshRate = 45 }).EffectiveRefreshRate == 45, "respect lower cap");
    Assert((low with { LowPowerMode = false }).EffectiveRefreshRate == 144, "restore requested rate");
    var json = System.Text.Json.JsonSerializer.Serialize(saved);
    Assert(!json.Contains("EffectiveRefreshRate") &&
        System.Text.Json.JsonSerializer.Deserialize<CursorSettings>(json) == saved, "serialize requested rate only");
    var budget = new ShellFrameBudget();
    var draws = Enumerable.Range(0, 60).Count(i => budget.Due(i * System.Diagnostics.Stopwatch.Frequency / 60, low, false));
    Assert(draws == 30, $"low-power native frames {draws}");
}

static void FramePacerSustains144Hz()
{
    const long frequency = 1_000_000;
    var pacer = new FramePacer();
    var rendered = 0;
    for (var frame = 1; frame <= 144; frame++)
    {
        var timestamp = (long)Math.Round(
            frame * frequency / 144d);
        if (pacer.ShouldRender(timestamp, frequency, 144))
        {
            rendered++;
        }
    }

    Assert(rendered >= 143, $"144 Hz pacing rendered {rendered}");
}

static void FramePacerProduces120Of144()
{
    const long frequency = 1_000_000;
    var pacer = new FramePacer();
    var rendered = 0;
    for (var frame = 1; frame <= 144; frame++)
    {
        var timestamp = (long)Math.Round(
            frame * frequency / 144d);
        if (pacer.ShouldRender(timestamp, frequency, 120))
        {
            rendered++;
        }
    }

    Assert(
        rendered is >= 119 and <= 121,
        $"120 Hz pacing rendered {rendered}");
}

static void AnimationSettingsAreClamped()
{
    var settings = new CursorSettings
    {
        TransitionSpeed = 100,
        VelocityStretchStrength = 10,
        InertiaSpeed = 100,
        ClickPulseDuration = 0,
        ClickPulseSize = 100,
        GlowStrength = -1
    }.Normalize();

    Assert(settings.TransitionSpeed == 30, "transition speed");
    Assert(settings.VelocityStretchStrength == 5, "stretch");
    Assert(settings.InertiaSpeed == 30, "inertia speed");
    Assert(settings.ClickPulseDuration == 0.1, "pulse duration");
    Assert(settings.ClickPulseSize == 64, "pulse size");
    Assert(settings.GlowStrength == 0, "glow");
}

static void VisualInertiaBuilds()
{
    var inertia = new VisualInertia();
    var inputVelocity = new Vector2(1_800, 0);
    for (var index = 0; index < 24; index++)
    {
        inertia.Step(inputVelocity, 1f / 144f, 12);
    }

    Assert(inertia.Amount.X < -0.35f, "visual mass trails pointer");
    Assert(inputVelocity == new Vector2(1_800, 0), "input velocity unchanged");
}

static void TypicalMotionProducesVisibleDrag()
{
    var inertia = new VisualInertia();
    for (var index = 0; index < 90; index++)
    {
        inertia.Step(new Vector2(600, 0), 1f / 144f, 12);
    }

    var drag = VisualInertia.ResolveAnchoredDrag(
        inertia.Amount,
        0.22);
    var tail = new Vector2(14, 10);
    var transformedTail = VisualInertia.ApplyAnchoredDrag(
        tail,
        Vector2.Zero,
        drag);

    Assert(drag.Length() > 2.5f, "typical drag is visible");
    Assert(
        transformedTail.X < tail.X - 1.5f,
        "cursor body visibly trails rightward travel");
}

static void VisualInertiaTrailsHotspot()
{
    var inertia = new VisualInertia();
    for (var index = 0; index < 48; index++)
    {
        inertia.Step(new Vector2(900, -600), 1f / 144f, 12);
    }

    Assert(inertia.Amount.X < 0, "horizontal lag opposes travel");
    Assert(inertia.Amount.Y > 0, "vertical lag opposes travel");
}

static void VisualInertiaReturnsToRest()
{
    var inertia = new VisualInertia();
    for (var index = 0; index < 24; index++)
    {
        inertia.Step(new Vector2(1_800, 0), 1f / 144f, 12);
    }
    for (var index = 0; index < 240; index++)
    {
        inertia.Step(Vector2.Zero, 1f / 144f, 12);
    }

    Assert(inertia.Amount.Length() < 0.001f, "inertia rest");
}

static void AnchoredDragFollowsFourDirections()
{
    var rightTravel = VisualInertia.ResolveAnchoredDrag(
        new Vector2(-1, 0),
        1.5);
    var leftTravel = VisualInertia.ResolveAnchoredDrag(
        new Vector2(1, 0),
        1.5);
    var upwardTravel = VisualInertia.ResolveAnchoredDrag(
        new Vector2(0, 1),
        1.5);
    var downwardTravel = VisualInertia.ResolveAnchoredDrag(
        new Vector2(0, -1),
        1.5);

    Assert(rightTravel.X < 0, "right travel drags body left");
    Assert(leftTravel.X > 0, "left travel drags body right");
    Assert(upwardTravel.Y > 0, "upward travel drags body down");
    Assert(downwardTravel.Y < 0, "downward travel drags body up");
}

static void AnchoredDragKeepsHotspotFixed()
{
    var anchor = new Vector2(240, 180);
    var transformed = VisualInertia.ApplyAnchoredDrag(
        anchor,
        anchor,
        new Vector2(-5, 3));
    Assert(transformed == anchor, "hotspot remains invariant");
}

static void AnchoredDragRemainsRestrained()
{
    const double maximum = 12;
    var directions = new[]
    {
        new Vector2(1, 0),
        new Vector2(-1, 0),
        new Vector2(0, 1),
        new Vector2(0, -1),
        new Vector2(4, -9)
    };
    foreach (var direction in directions)
    {
        var drag = VisualInertia.ResolveAnchoredDrag(
            direction * 5,
            1.5,
            maximum);
        Assert(
            drag.Length() <= maximum + 0.001,
            "anchored drag is bounded");
    }
}

static void AnchoredDragReboundsAfterStop()
{
    var inertia = new VisualInertia();
    for (var index = 0; index < 72; index++)
    {
        inertia.Step(new Vector2(1_800, 0), 1f / 144f, 12);
    }

    var crossedAnchor = false;
    for (var index = 0; index < 120; index++)
    {
        var amount = inertia.Step(Vector2.Zero, 1f / 144f, 12);
        crossedAnchor |= amount.X > 0.002f;
    }

    Assert(crossedAnchor, "visual mass crosses the anchor during rebound");
}

static void ExpandedInertiaRangeExceedsLegacyMaximum()
{
    var legacyMaximum = VisualInertia.ResolveAnchoredDrag(
        new Vector2(-1, 0),
        1.5);
    var expandedMaximum = VisualInertia.ResolveAnchoredDrag(
        new Vector2(-1, 0),
        5);

    Assert(
        expandedMaximum.Length() > legacyMaximum.Length() * 1.8f,
        "5x strength produces meaningfully larger drag");
    Assert(
        expandedMaximum.Length() < 22.1f,
        "5x strength remains bounded");
}

static void VisualInertiaSurvivesLongFrames()
{
    var inertia = new VisualInertia();
    var amount = inertia.Step(
        new Vector2(100_000, -100_000),
        5,
        30);
    Assert(
        float.IsFinite(amount.X) && float.IsFinite(amount.Y),
        "finite inertia");
    Assert(amount.Length() <= 1.351f, "bounded inertia");
}

static void LegacyTrailSettingsAreIgnored()
{
    const string json = """
        {
          "schemaVersion": 1,
          "name": "Legacy Trail",
          "settings": {
            "preset": "VibeMinimal",
            "trailLength": 24,
            "trailFadeDuration": 1.5
          }
        }
        """;

    var imported = CursorThemeCodec.Deserialize(json);
    var exported = CursorThemeCodec.Serialize(
        imported.Settings,
        "Without Trail");
    Assert(
        !exported.Contains(
            "trailLength",
            StringComparison.OrdinalIgnoreCase),
        "trail length removed");
    Assert(
        !exported.Contains(
            "trailFadeDuration",
            StringComparison.OrdinalIgnoreCase),
        "trail fade removed");
}

static void RightClickColorIsSafe()
{
    var settings = new CursorSettings
    {
        RightClickColor = "orange"
    }.Normalize();

    Assert(settings.RightClickColor == "#FF987A", "right-click color");
}

static void LegacyDotSizeMigrates()
{
    var migrated = new CursorSettings
    {
        Preset = CursorPreset.SoftDot,
        CursorSize = 0.78,
        AnimationRevision = 2
    }.Normalize();
    Assert(
        Math.Abs(migrated.CursorSize - 0.94) < 0.0001,
        "legacy dot size");
    Assert(migrated.AnimationRevision == 3, "animation revision");

    var custom = new CursorSettings
    {
        Preset = CursorPreset.SoftDot,
        CursorSize = 1.2,
        AnimationRevision = 2
    }.Normalize();
    Assert(
        Math.Abs(custom.CursorSize - 1.2) < 0.0001,
        "custom dot size preserved");
}

static void ThemeFilesRoundTrip()
{
    var original = PresetCatalog.Create(CursorPreset.NeonTrail) with
    {
        LinkStyle = LinkCursorStyle.Hand,
        HideNativeCursor = false,
        CursorSize = 1.17
    };
    var json = CursorThemeCodec.Serialize(original, "Round Trip");
    var imported = CursorThemeCodec.Deserialize(json);

    Assert(imported.Name == "Round Trip", "theme name");
    Assert(imported.Settings.Preset == CursorPreset.NeonTrail, "theme preset");
    Assert(imported.Settings.LinkStyle == LinkCursorStyle.Hand, "theme link style");
    Assert(!imported.Settings.HideNativeCursor, "theme native cursor mode");
    Assert(
        Math.Abs(imported.Settings.CursorSize - 1.17) < 0.0001,
        "theme cursor size");
}

static void ThemeImportNormalizesValues()
{
    const string json = """
        {
          "schemaVersion": 1,
          "name": "Unsafe",
          "settings": {
            "refreshRate": 999,
            "accentColor": "invalid"
          }
        }
        """;

    var imported = CursorThemeCodec.Deserialize(json);
    Assert(imported.Settings.RefreshRate == 240, "import refresh rate");
    Assert(imported.Settings.AccentColor == "#70F6D2", "import accent");
}

static void UnknownThemeSchemaIsRejected()
{
    const string json = """
        {
          "schemaVersion": 99,
          "name": "Future",
          "settings": {}
        }
        """;

    try
    {
        CursorThemeCodec.Deserialize(json);
        throw new InvalidOperationException("schema accepted");
    }
    catch (InvalidDataException)
    {
    }
}

static void SpringConverges()
{
    var spring = new SpringMotion();
    spring.Reset(Vector2.Zero);

    var target = new Vector2(100, 50);
    for (var index = 0; index < 240; index++)
    {
        spring.Step(target, 1f / 240f, 20, 0.92f);
    }

    Assert(Vector2.Distance(spring.Position, target) < 0.05f, "convergence");
}

static void SpringSurvivesLongFrames()
{
    var spring = new SpringMotion();
    spring.Reset(Vector2.Zero);
    var result = spring.Step(new Vector2(100, 100), 5, 20, 0.92f);
    Assert(float.IsFinite(result.X) && float.IsFinite(result.Y), "finite result");
}

static void AnchoredDragAvoidsCollapseAtFiveX()
{
    var anchor = Vector2.Zero;
    var tail = new Vector2(17, 13);
    // 向右下满速移动时，拖尾向量指向左上 (-1, -1)，旧版秩一矩阵会把箭头压扁到几乎为零。
    var lagAmount = Vector2.Normalize(new Vector2(-1, -1));
    var drag = VisualInertia.ResolveAnchoredDrag(lagAmount, 5.0);
    var deformed = VisualInertia.ApplyAnchoredDrag(tail, anchor, drag);
    var restLength = tail.Length();
    var deformedProjection = Vector2.Dot(deformed, Vector2.Normalize(tail));
    Assert(
        deformedProjection >= restLength * 0.45f,
        $"5x southeast drag collapsed projection to {deformedProjection}");
    Assert(
        VisualInertia.ApplyAnchoredDrag(anchor, anchor, drag) == anchor,
        "hotspot stays fixed at 5x");
}

static void RadialStretchIsSymmetricAcrossDirections()
{
    var center = new Vector2(128, 128);
    var rightPoint = center + new Vector2(8, 0);
    var leftPoint = center + new Vector2(-8, 0);
    var downPoint = center + new Vector2(0, 8);
    var upPoint = center + new Vector2(0, -8);

    var rightLag = VisualInertia.ApplyRadialStretch(
        rightPoint, center, new Vector2(1, 0), 1.5);
    var leftLag = VisualInertia.ApplyRadialStretch(
        leftPoint, center, new Vector2(-1, 0), 1.5);
    var downLag = VisualInertia.ApplyRadialStretch(
        downPoint, center, new Vector2(0, 1), 1.5);
    var upLag = VisualInertia.ApplyRadialStretch(
        upPoint, center, new Vector2(0, -1), 1.5);

    var dRight = Vector2.Distance(center, rightLag);
    var dLeft = Vector2.Distance(center, leftLag);
    var dDown = Vector2.Distance(center, downLag);
    var dUp = Vector2.Distance(center, upLag);
    Assert(dRight > 8.4f, "radial stretch elongates along travel axis");
    Assert(Math.Abs(dRight - dLeft) < 0.001f, "horizontal radial symmetry");
    Assert(Math.Abs(dRight - dDown) < 0.001f, "vertical radial symmetry");
    Assert(Math.Abs(dDown - dUp) < 0.001f, "all-quadrant symmetry");
}

static void ElevatedAndFullscreenWindowsYieldOverlay()
{
    Assert(
        !CursorVisibilityPolicy.ShouldRenderOverlay(
            CursorState.Arrow,
            shellFallbackEnabled: false,
            pointerOverProtectedShell: false,
            pointerOverElevatedWindow: true,
            fullscreenYieldActive: false),
        "elevated window yields even if shell fallback disabled");
    Assert(
        !CursorVisibilityPolicy.ShouldRenderOverlay(
            CursorState.Arrow,
            shellFallbackEnabled: true,
            pointerOverProtectedShell: false,
            pointerOverElevatedWindow: false,
            fullscreenYieldActive: true),
        "fullscreen app yields overlay");
}

static void TaskmgrIsProtectedSurface()
{
    Assert(
        ProtectedShellClassifier.IsProtectedSurface(
            "Taskmgr",
            "TaskManagerWindow",
            "TaskManagerWindow"),
        "Task Manager recognized as protected");
}

static void LegacySettingsPreserveSafetyDefaults()
{
    const string legacyJson = """
        {
          "preset": "VibeMinimal",
          "cursorSize": 0.9
        }
        """;
    var loaded = System.Text.Json.JsonSerializer.Deserialize<CursorSettings>(
        legacyJson,
        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    Assert(loaded.PauseInFullscreen, "legacy config defaults PauseInFullscreen true");
    Assert(loaded.ClickAnchorSnap, "legacy config defaults ClickAnchorSnap true");

    var explicitFalse = System.Text.Json.JsonSerializer.Deserialize<CursorSettings>(
        """{"pauseInFullscreen":false,"clickAnchorSnap":false}""",
        new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    Assert(!explicitFalse.PauseInFullscreen, "explicit false preserved");
    Assert(!explicitFalse.ClickAnchorSnap, "explicit false preserved for snap");
}

static void HelpStateAndMiddleButtonSnapshotWork()
{
    var snapshot = new CursorSnapshot(
        10,
        20,
        CursorState.Help,
        IsVisible: true,
        IsLeftButtonDown: false,
        IsRightButtonDown: false,
        Handle: 123,
        IsMiddleButtonDown: true);
    Assert(snapshot.State == CursorState.Help, "help state");
    Assert(snapshot.IsMiddleButtonDown, "middle button snapshot");
}

static void SpringSnapReducesOvershoot()
{
    var spring = new SpringMotion();
    spring.Reset(new Vector2(0, 0));
    var target = new Vector2(100, 0);
    spring.SnapToward(target, positionBlend: 0.72f, velocityRetention: 0.35f);
    Assert(
        Math.Abs(spring.Position.X - 72f) < 0.01f,
        "snap moves position 72% toward target");
}

static void MotionSettlesForIdleSleep()
{
    var spring = new SpringMotion();
    spring.Reset(new Vector2(50, 50));
    Assert(spring.IsSettled(new Vector2(50, 50)), "spring settled at target");

    var inertia = new VisualInertia();
    Assert(inertia.IsSettled(), "fresh inertia settled");
    inertia.Step(new Vector2(1200, 0), 1f / 144f, 12);
    Assert(!inertia.IsSettled(), "moving inertia not settled");
}

static void ThemeCodecPreservesFullscreenAndSnapFlags()
{
    var original = PresetCatalog.Create(CursorPreset.VibeMinimal) with
    {
        PauseInFullscreen = false,
        ClickAnchorSnap = false
    };
    var json = CursorThemeCodec.Serialize(original, "Flags RoundTrip");
    var restored = CursorThemeCodec.Deserialize(json);
    Assert(!restored.Settings.PauseInFullscreen, "fullscreen flag round-trip");
    Assert(!restored.Settings.ClickAnchorSnap, "anchor snap flag round-trip");
}

static void PresetResetPreservesNewGlobalFlags()
{
    var global = PresetCatalog.Create(CursorPreset.VibeMinimal) with
    {
        PauseInFullscreen = false,
        ClickAnchorSnap = false,
        ShowTrayIcon = false
    };
    var profiles = new PresetProfiles(global);
    var reset = profiles.Reset(CursorPreset.SoftDot, global);
    Assert(!reset.PauseInFullscreen, "reset preserves PauseInFullscreen");
    Assert(!reset.ClickAnchorSnap, "reset preserves ClickAnchorSnap");
    Assert(!reset.ShowTrayIcon, "reset preserves ShowTrayIcon");
}

static void AnchoredDragPreservesGeometryAcrossAllDiagonals()
{
    var anchor = Vector2.Zero;
    var tail = new Vector2(17, 13);
    var diagonals = new[]
    {
        Vector2.Normalize(new Vector2(1, 1)),
        Vector2.Normalize(new Vector2(-1, 1)),
        Vector2.Normalize(new Vector2(1, -1)),
        Vector2.Normalize(new Vector2(-1, -1))
    };
    foreach (var dir in diagonals)
    {
        var drag = VisualInertia.ResolveAnchoredDrag(dir, 5.0);
        var deformed = VisualInertia.ApplyAnchoredDrag(tail, anchor, drag);
        var projection = Vector2.Dot(deformed, Vector2.Normalize(tail));
        Assert(projection >= tail.Length() * 0.45f, $"diagonal {dir} did not collapse");
    }
}

static void RadialStretchKeepsCenterInvariant()
{
    var center = new Vector2(128, 128);
    var result = VisualInertia.ApplyRadialStretch(
        center,
        center,
        new Vector2(1, -1),
        5.0);
    Assert(result == center, "radial stretch keeps center invariant");
}

static void HelpStateRendersInNormalDesktopAndYieldsInShell()
{
    Assert(
        CursorVisibilityPolicy.ShouldRenderOverlay(
            CursorState.Help,
            shellFallbackEnabled: true,
            pointerOverProtectedShell: false),
        "Help renders normally on desktop");
    Assert(
        !CursorVisibilityPolicy.ShouldRenderOverlay(
            CursorState.Help,
            shellFallbackEnabled: true,
            pointerOverProtectedShell: true),
        "Help yields over protected shell");
}

static void SpringSnapHandlesUninitializedState()
{
    var spring = new SpringMotion();
    var target = new Vector2(320, 240);
    spring.SnapToward(target);
    Assert(spring.Position == target, "uninitialized snap initializes at target");
}

static void VisualInertiaSettlesAfterRebound()
{
    var inertia = new VisualInertia();
    for (var i = 0; i < 60; i++)
    {
        inertia.Step(new Vector2(1200, -400), 1f / 144f, 12);
    }

    for (var i = 0; i < 360; i++)
    {
        inertia.Step(Vector2.Zero, 1f / 144f, 12);
    }

    Assert(inertia.IsSettled(), "inertia settles back to idle threshold");
}

static void ButtonAnimationDefaults()
{
    var original = CursorThemeCodec.Deserialize("""{"settings":{}}""").Settings;
    var invalid = original with
    {
        LeftButtonAnimation = (ButtonAnimation)(-1),
        MiddleButtonAnimation = (ButtonAnimation)99,
        RightButtonAnimation = (ButtonAnimation)404
    };
    Assert(invalid.Normalize() == original, "invalid animations restore their own defaults");
    foreach (var preset in Enum.GetValues<CursorPreset>())
    {
        var defaults = PresetCatalog.Create(preset);
        Assert(defaults.LeftButtonAnimation == ButtonAnimation.Primary &&
            defaults.MiddleButtonAnimation == ButtonAnimation.Squeeze &&
            defaults.RightButtonAnimation == ButtonAnimation.Secondary, "original mapping");
        Assert(original.LeftButtonAnimation == defaults.LeftButtonAnimation &&
            original.MiddleButtonAnimation == defaults.MiddleButtonAnimation &&
            original.RightButtonAnimation == defaults.RightButtonAnimation, "legacy theme");
    }
}

static void ButtonAnimationPersistence()
{
    var current = PresetCatalog.Create(CursorPreset.WindowsClassic) with
    {
        LeftButtonAnimation = ButtonAnimation.None,
        MiddleButtonAnimation = ButtonAnimation.Primary,
        RightButtonAnimation = ButtonAnimation.Primary
    };
    var profile = new PresetProfiles(current);
    var other = profile.Get(CursorPreset.SoftDot, current);
    Assert(other == PresetCatalog.Create(CursorPreset.SoftDot), "another preset keeps its bindings");
    Assert(profile.Get(current.Preset, other) == current, "restore disabled and repeated bindings");
    var theme = CursorThemeCodec.Deserialize(CursorThemeCodec.Serialize(current));
    Assert(theme.Settings == current, "button bindings survive theme export");
    Assert(profile.Reset(current.Preset, current) == PresetCatalog.Create(current.Preset),
        "profile reset restores bindings");
}

static void ButtonAnimationCombinations()
{
    var options = Enum.GetValues<ButtonAnimation>();
    foreach (var preset in Enum.GetValues<CursorPreset>())
    foreach (var left in options)
    foreach (var middle in options)
    foreach (var right in options)
    {
        var defaults = PresetCatalog.Create(preset);
        var settings = defaults with
        {
            LeftButtonAnimation = left,
            MiddleButtonAnimation = middle,
            RightButtonAnimation = right
        };
        var expected = new ClickFeedback();
        var actual = new ClickFeedback();
        // Each possible chord, including overlapping holds and rolling releases.
        foreach (int mask in new[] { 1, 3, 2, 6, 7, 5, 4, 0 })
        {
            var held = new HashSet<ButtonAnimation>();
            if ((mask & 1) != 0) held.Add(left);
            if ((mask & 2) != 0) held.Add(middle);
            if ((mask & 4) != 0) held.Add(right);

            for (int frame = 0; frame < (mask == 0 ? 120 : 15); frame++)
            {
                actual.Step((mask & 1) != 0, (mask & 4) != 0, (mask & 2) != 0, 0.01, settings);
                expected.Step(held.Contains(ButtonAnimation.Primary), held.Contains(ButtonAnimation.Secondary),
                    held.Contains(ButtonAnimation.Squeeze), 0.01, defaults);

                Assert(actual.Left == expected.Left && actual.Right == expected.Right &&
                    actual.Middle == expected.Middle && actual.LeftDeformation == expected.LeftDeformation &&
                    actual.RightDeformation == expected.RightDeformation && actual.MiddleScale == expected.MiddleScale &&
                    actual.IsAnimating == expected.IsAnimating, "remapped hold, tint and rebound");
            }
        }
        Assert(!actual.IsAnimating, "all combinations settle");
    }
}

static void SharedAnimationRelease()
{
    var settings = PresetCatalog.Create(CursorPreset.WindowsClassic) with
    {
        LeftButtonAnimation = ButtonAnimation.None,
        MiddleButtonAnimation = ButtonAnimation.Primary,
        RightButtonAnimation = ButtonAnimation.Primary
    };
    var f = new ClickFeedback();
    f.Step(true, false, false, 0.05, settings);
    Assert(!f.IsAnimating && f.Left == 0 && f.Right == 0 && f.Middle == 0, "disabled key stays idle");
    for (int i = 0; i < 10; i++)
        f.Step(false, true, false, 0.02, settings);
    f.Step(false, true, true, 0.04, settings);
    f.Step(false, false, true, 0.04, settings);
    Assert(f.WindowsWingFold == 0.5 && f.Left == 1 && !f.IsAnimating, "second button keeps wings folded");
    f.Step(true, false, false, 0.04, settings);
    Assert(f.WindowsWingFold < 0 && f.ArrowDeflection == 0 && f.MiddleScale == 1,
        "just the folded wings rebound on the last release");
}

static void ReleaseEnergyIsPersisted()
{
    var original = CursorThemeCodec.Deserialize("""{"settings":{}}""").Settings;
    Assert(original.ReleaseBounceEnergy == 1, "legacy themes get the default");
    foreach (var (raw, expected) in new[] { (-1d, 0d), (6d, 4d), (double.NaN, 1d), (2.35, 2.35) })
    {
        var normalized = (original with { ReleaseBounceEnergy = raw }).Normalize();
        Assert(normalized.ReleaseBounceEnergy == expected, "energy limits");
        var imported = CursorThemeCodec.Deserialize(CursorThemeCodec.Serialize(normalized));
        Assert(imported.Settings.ReleaseBounceEnergy == expected, "theme round trip");
    }
    var profiles = new PresetProfiles(original);
    profiles.Remember(original with { ReleaseBounceEnergy = 0 });
    var dot = profiles.Get(CursorPreset.SoftDot, original);
    Assert(dot.ReleaseBounceEnergy == 1, "other presets keep their own setting");
    profiles.Remember(dot with { ReleaseBounceEnergy = 3 });
    var restored = new PresetProfiles(original with { ReleaseBounceEnergy = 0 }, profiles.Snapshot());
    Assert(restored.Get(CursorPreset.SoftDot, original).ReleaseBounceEnergy == 3, "restore saved value");
    Assert(restored.Reset(CursorPreset.SoftDot, original).ReleaseBounceEnergy == 1, "preset reset");
}

static void ReleaseOscillatesAndSettles()
{
    foreach (var preset in Enum.GetValues<CursorPreset>())
    foreach (var hz in new[] { 30, 60, 144, 240 })
    foreach (var button in new[] { 0, 1, 2 })
    {
        var settings = PresetCatalog.Create(preset);
        var click = new ClickFeedback();
        double dt = 1d / hz;
        for (int frame = 0; frame < hz; frame++)
            click.Step(button == 0, button == 2, button == 1, dt, settings);

        Assert(!click.IsAnimating, "stationary hold can sleep");
        int sign = -1, reversals = 0;
        double peak = 0, lastPeak = 1, opacity = 1;
        for (int frame = 0; frame < hz; frame++)
        {
            click.Step(false, false, false, dt, settings);
            double displacement = button switch
            {
                0 => click.LeftDeformation,
                1 => (1 - click.MiddleScale) / 0.18,
                _ => click.RightDeformation
            };
            double paint = click.Left + click.Middle + click.Right;
            Assert(paint >= 0 && paint <= opacity, "release colour never flashes again");
            opacity = paint;
            if (button != 1)
                Assert(click.MiddleScale == 1, "no global pulse for side buttons");

            // At 30 Hz the first frame is already near peak extension.
            if (displacement < 0 || peak > 0)
            {
                if (displacement * sign < 0)
                {
                    Assert(peak > 0 && peak < lastPeak, $"damped half cycles {preset} {hz} button={button} frame={frame} peak={peak} previous={lastPeak}");
                    lastPeak = peak;
                    peak = 0;
                    sign = -sign;
                    reversals++;
                }
                peak = Math.Max(peak, Math.Abs(displacement));
            }
            if (!click.IsAnimating)
                break;
        }
        Assert(reversals >= 5, "repeated oscillations");
        Assert(!click.IsAnimating && click.MiddleScale == 1 &&
            click.LeftDeformation == 0 && click.RightDeformation == 0, "returns to rest");
    }
}

static void ReleaseEnergyAndTiming()
{
    double Sample(double energy, int steps)
    {
        var settings = PresetCatalog.Create(CursorPreset.VibeMinimal) with { ReleaseBounceEnergy = energy };
        var click = new ClickFeedback();
        for (int i = 0; i < 20; i++)
            click.Step(true, false, false, 0.01, settings);
        for (int i = 0; i < steps; i++)
            click.Step(false, false, false, 0.04 / steps, settings);
        return -click.LeftDeformation;
    }
    double normal = Sample(1, 1);
    Assert(normal > 0.70 && normal < 0.71, "opposite excursion of the compressed wing");
    Assert(Sample(0, 4) == 0, "disabled spring");
    Assert(Math.Abs(Sample(1, 10) - normal) < 1e-12, "same time, different frame sizes");
    Assert(Math.Abs(Sample(4, 6) - 2 * normal) < 1e-12, "amplitude follows square root of energy");
    Assert(Math.Abs(Sample(0.25, 2) - normal / 2) < 1e-12, "low energy");
}

static void MiddleFeedbackWithoutBounce()
{
    var settings = new CursorSettings { ReleaseBounceEnergy = 0 };
    var click = new ClickFeedback();
    click.Step(false, false, true, 0.01, settings);
    double startScale = click.MiddleScale;
    for (int i = 0; i < 99; i++)
        click.Step(false, false, true, 0.01, settings);
    Assert(Math.Abs(click.MiddleScale - 0.82) < 1e-10 && click.MiddleScale < startScale, "contracts");
    Assert(!click.IsAnimating && click.Middle == 1, "stable hold");
    click.Step(false, false, false, 0.01, settings);
    Assert(click.MiddleScale > 0.82 && click.MiddleScale < 1, "smooth release without overshoot");
    click.Step(false, false, false, 0.03, settings);
    for (int i = 0; i < 20; i++)
    {
        click.Step(false, false, false, 0.01, settings);
        Assert(click.MiddleScale == 1, "no oscillation");
    }
    Assert(click.Middle == 0 && !click.IsAnimating, "settled without extra effects");
}

static void ClicksDoNotStack()
{
    var settings = new CursorSettings { ReleaseBounceEnergy = 4 };
    var click = new ClickFeedback();
    click.Step(true, false, true, 0.02, settings);
    click.Step(true, false, false, 0.04, settings);
    Assert(click.LeftDeformation > 0 && click.MiddleScale > 1, "independent release during chord");
    click.Step(false, false, false, 0.04, settings);
    Assert(click.LeftDeformation < 0, "left release");
    for (int i = 0; i < 250; i++)
    {
        click.Step(false, i % 7 == 0, i % 11 == 0, 0.009, settings);
        Assert(Math.Abs(click.RightDeformation) < 2 &&
            click.MiddleScale is >= 0.82 and <= 1.36, "bounded energy on repeated taps");
    }
    click.Step(false, false, true, 0.02, settings);
    click.Reset();
    click.Step(false, false, false, 0.02, settings);
    Assert(click.MiddleScale == 1 && !click.IsAnimating, "no ghost release");
}

static void ReboundTracksDeformation()
{
    var settings = PresetCatalog.Create(CursorPreset.VibeMinimal);
    var tap = new ClickFeedback();
    var hold = new ClickFeedback();
    for (int i = 0; i < 30; i++)
        hold.Step(true, false, false, 0.01, settings);
    tap.Step(true, false, false, 0.01, settings);
    var depth = tap.LeftDeformation;
    tap.Step(false, false, false, 0.04, settings);
    hold.Step(false, false, false, 0.04, settings);
    Assert(tap.LeftDeformation < 0 && depth < 0.5 &&
        Math.Abs(tap.LeftDeformation - hold.LeftDeformation * depth) < 1e-9, "actual depth drives amplitude");
    Assert(tap.RightDeformation == 0 && hold.RightDeformation == 0, "unpressed wing stays fixed");

    var arrow = PresetCatalog.Create(CursorPreset.NeonTrail);
    var twist = new ClickFeedback();
    for (int i = 0; i < 30; i++)
        twist.Step(false, true, false, 0.01, arrow);
    for (int i = 0; i < 2; i++)
        twist.Step(false, false, false, 0.05, arrow);
    hold.Step(false, false, false, 0.03, settings);
    hold.Step(false, false, false, 0.03, settings);
    Assert(twist.LeftDeformation == 0 && twist.RightDeformation < 0 && hold.LeftDeformation > 0,
        "twist settles more slowly than a wing");
}

static void CutArrowMirrorsCornerMotion()
{
    const CursorPreset preset = CursorPreset.NeonTrail;
    foreach (var hz in new[] { 30, 60, 144, 240 })
    foreach (double energy in new[] { 0d, 1d, 4d })
    {
        var settings = PresetCatalog.Create(preset) with { ReleaseBounceEnergy = energy };
        var left = new ClickFeedback();
        var right = new ClickFeedback();
        var middle = new ClickFeedback();
        var both = new ClickFeedback();
        bool swungBack = false;
        for (int i = 0; i < 2 * hz; i++)
        {
            bool down = i < hz / 2;
            double dt = 1d / hz;
            left.Step(down, false, false, dt, settings);
            right.Step(false, down, false, dt, settings);
            middle.Step(false, false, down, dt, settings);
            both.Step(down, down, false, dt, settings);
            Assert(left.ArrowDeflection == -right.ArrowDeflection, "opposite throughout press and release");
            Assert(left.CutCornerOffsets.Right == 0 && right.CutCornerOffsets.Left == 0,
                "one corner per button, including on overshoot");
            Assert(left.CutCornerOffsets.Left == right.CutCornerOffsets.Right &&
                left.CutCornerOffsets.Left == -1.4 * left.ArrowDeflection, "equal mirrored insets");
            Assert(both.CutCornerOffsets == (left.CutCornerOffsets.Left, right.CutCornerOffsets.Right),
                "both corners fold when tilts cancel");
            Assert(middle.CutCornerOffsets == (0, 0), "middle does not pull either corner");
            Assert(left.ArrowCompression == 0 && left.MiddleScale == 1, "left does not shrink the arrow");
            Assert(both.ArrowDeflection == 0 && middle.ArrowDeflection == 0, "no twist on chord or middle");
            if (down)
                Assert(left.ArrowDeflection < 0 && middle.MiddleScale < 1, "tilt and squeeze are distinct");
            else
                swungBack |= left.ArrowDeflection > 0;
        }
        Assert(swungBack == (energy > 0), "opposite recoil follows energy setting");
        Assert(!left.IsAnimating && !right.IsAnimating && !both.IsAnimating, "returns to neutral");
        left.Step(true, false, false, 0.04, settings, CursorState.Link);
        Assert(left.ArrowCompression > 0 && left.ArrowDeflection == 0, "link behaviour stays separate");
    }
}

static void WindowsWingsStayIndependent()
{
    foreach (var hz in new[] { 30, 60, 144, 240 })
    foreach (double energy in new[] { 0d, 1d, 4d })
    {
        var settings = PresetCatalog.Create(CursorPreset.WindowsClassic) with { ReleaseBounceEnergy = energy };
        var left = new ClickFeedback();
        var right = new ClickFeedback();
        var middle = new ClickFeedback();
        var both = new ClickFeedback();
        bool opened = false;
        for (int i = 0; i < hz * 2; i++)
        {
            var down = i < hz / 2;
            var dt = 1d / hz;
            left.Step(down, false, false, dt, settings);
            right.Step(false, down, false, dt, settings);
            middle.Step(false, false, down, dt, settings);
            both.Step(down, down, false, dt, settings);
            Assert(left.ArrowCompression == 0 && left.ArrowDeflection == 0 &&
                left.MiddleScale == 1, "no rotation or whole shape squeeze");
            Assert(middle.WindowsWingFold == 0 && middle.ArrowDeflection == 0, "middle only scales");
            Assert(left.WindowsWingFold == left.LeftDeformation * 0.5,
                "both compression and outward recoil are at half travel");
            Assert(right.WindowsWingFold == 0 && right.ArrowDeflection == right.RightDeformation,
                "right still rotates");
            Assert(both.WindowsWingFold == left.WindowsWingFold &&
                both.ArrowDeflection == right.ArrowDeflection, "independent springs");
            if (down)
                Assert(left.WindowsWingFold > 0 && left.WindowsWingFold <= 0.5, "small inward fold");
            else
                opened |= left.WindowsWingFold < 0;
        }
        Assert(opened == (energy > 0), "only overshoot when enabled");
        Assert(!both.IsAnimating && both.WindowsWingFold == 0 && both.ArrowDeflection == 0, "restored");
        left.Step(true, false, false, 0.04, settings, CursorState.Link);
        Assert(left.WindowsWingFold == 0 && left.ArrowCompression > 0, "no wing effect on a link");
    }
}

static void ReleaseCannotChangeShapes()
{
    var settings = new CursorSettings();
    var click = new ClickFeedback();
    click.Step(true, true, false, 0.04, settings);
    click.Step(true, false, false, 0.04, settings);
    click.OnShapeChanged();
    Assert(click.RightDeformation == 0 && click.Right == 0 && click.LeftDeformation > 0,
        "cancel only unheld motion");
    click.Step(true, false, false, 0.01, settings, CursorState.Link);
    Assert(click.RightDeformation == 0, "no ghost twist");
}

static void Assert(bool condition, string label)
{
    if (!condition)
    {
        throw new InvalidOperationException(label);
    }
}

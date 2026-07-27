using System.Numerics;
using MorphCursor.Core;

var tests = new (string Name, Action Run)[]
{
    ("Settings are clamped", SettingsAreClamped),
    ("Invalid color uses fallback", InvalidColorUsesFallback),
    ("Link style defaults to circle", LinkStyleDefaultsToCircle),
    ("Legacy hand themes normalize to circle", LegacyHandNormalizesToCircle),
    ("Shell fallback is enabled by default", ShellFallbackIsEnabledByDefault),
    ("Auto start is opt-in", AutoStartIsOptIn),
    ("Native cursor hiding is enabled by default", NativeCursorHidingIsEnabledByDefault),
    ("Presets have distinct behavior", PresetsHaveDistinctBehavior),
    ("Stage 4 presets use minimal base shapes", StageFourPresetsUseMinimalShapes),
    ("Preset profiles remember custom values", PresetProfilesRememberValues),
    ("Preset profiles survive JSON round-trip", PresetProfilesRoundTrip),
    ("Preset reset preserves global behavior", PresetResetPreservesGlobals),
    ("Taskbar classifier covers preview surfaces", TaskbarClassifierCoversPreviews),
    ("Quick Settings surfaces use native fallback", QuickSettingsSurfacesUseFallback),
    ("Stacked Start context menu uses native fallback", StackedStartContextMenuUsesFallback),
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
    ("Spring survives long frames", SpringSurvivesLongFrames)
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
    Assert(settings.FollowFrequency == 1, "follow frequency");
    Assert(settings.DampingRatio == 2, "damping ratio");
    Assert(settings.CursorSize == 3, "cursor size");
    Assert(settings.StrokeWidth == 4, "stroke width");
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

static void LegacyHandNormalizesToCircle()
{
    var settings = new CursorSettings
    {
        LinkStyle = LinkCursorStyle.Hand
    }.Normalize();
    Assert(settings.LinkStyle == LinkCursorStyle.Circle, "legacy hand migration");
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
    Assert(settings.VelocityStretchStrength == 1.5, "stretch");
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
    Assert(imported.Settings.LinkStyle == LinkCursorStyle.Circle, "theme link style");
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

static void Assert(bool condition, string label)
{
    if (!condition)
    {
        throw new InvalidOperationException(label);
    }
}

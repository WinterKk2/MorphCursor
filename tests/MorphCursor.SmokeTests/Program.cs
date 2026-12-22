using System.Numerics;
using MorphCursor.Core;

var tests = new (string Name, Action Run)[]
{
    ("Settings are clamped", SettingsAreClamped),
    ("Invalid color uses fallback", InvalidColorUsesFallback),
    ("Link style defaults to circle", LinkStyleDefaultsToCircle),
    ("Hand link style is preserved", HandLinkStyleIsPreserved),
    ("Preset profiles remember link style", PresetProfilesRememberLinkStyle),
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
    ("Win+S search uses the native fallback", SearchPanelUsesFallback),
    ("Win+S fallback respects user settings and exit", SearchPanelFallbackTransitions),
    ("Only search-hosted WebViews get the search fallback", SearchHostedChildUsesFallback),
    ("Stacked Start context menu uses native fallback", StackedStartContextMenuUsesFallback),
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
    ("Visual inertia settles after rebound", VisualInertiaSettlesAfterRebound)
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
        "classic menus still require visible Start");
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
        ClickAnchorSnap = false
    };
    var profiles = new PresetProfiles(global);
    var reset = profiles.Reset(CursorPreset.SoftDot, global);
    Assert(!reset.PauseInFullscreen, "reset preserves PauseInFullscreen");
    Assert(!reset.ClickAnchorSnap, "reset preserves ClickAnchorSnap");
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

static void Assert(bool condition, string label)
{
    if (!condition)
    {
        throw new InvalidOperationException(label);
    }
}

# MorphCursor

[English](README.md) | [简体中文](README.zh-CN.md)

<img src="assets/morphcursor-banner.png" alt="MorphCursor — a responsive, animated companion for the Windows pointer" width="800">

MorphCursor is an experimental Windows cursor overlay that renders a responsive,
animated companion to the native pointer. It reads the cursor state selected by
the foreground application and changes appearance for links, text fields,
resize handles, waiting states, and mouse presses.

> [MorphCursor 7.2.4 for Windows x64](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.2.4) adds a themed fallback pointer for Windows Search (Win+S) and the Windows 11 Win+X menu when Start is already open.

## What works

- Click-through, no-activation, always-on-top transparent overlay.
- Reads the global cursor position and current `HCURSOR`.
- Classifies common Windows cursor states.
- Spring-smoothed movement, direction-aware visual inertia, and press feedback.
- Compact 256 px overlay with a high-resolution, 30–240 Hz cursor loop.
- Continuous fold/squeeze/rotate state transitions without cross-fading.
- Preset-specific left/right responses without expanding click halos.
- V wings contract, Cut Arrow compresses, and Soft Dot draws inward.
- Stage 4.2 maps V left/right presses to the matching wing and keeps Cut Arrow
  interiors solid.
- Stage 4.3 restores the original tilted V silhouette, simplifies text cursors
  to one vertical line, and adds an animated Windows Classic preset.
- Stage 4.4 redraws V as one continuous equal-leg path, retracts only the
  selected rear leg on a press, and gives Wait and App Starting distinct
  rotating-line animations.
- Stage 4.5 chooses transitions from both the outgoing and incoming state:
  Soft Dot expands directly into Link, radial states morph into one another,
  resize states rotate, and App Starting adds motion without replacing Arrow.
- Stage 5.0 removes opacity swapping from Arrow-to-Link transitions. V becomes
  an open arc and closes into a circle; filled arrows inflate their perimeter
  while their fill contracts geometrically into the hotspot.
- Hotspot-anchored visual inertia adds direction-aware stretch and a restrained
  rebound without changing the Windows pointer position or application hit
  testing. Strength and response speed are independently adjustable and saved
  per preset.
- Version 7.1.4 treats the hotspot as a fixed mechanical anchor and uses a
  signed drag matrix instead of rotation or unsigned axis scaling. Right,
  left, up, and down travel now displace the cursor body in the exact opposite
  direction. Ordinary motion remains visible at the default strength, and the
  adjustable strength range now extends to 1.5 with a 12 px maximum.
- Stage 6 makes inertia lean with the full two-dimensional movement direction,
  centers the Wait/App Starting spinner line, covers Windows Open With
  surfaces, and enlarges the Soft Dot default.
- Stage 7 adds a self-contained Windows x64 package, per-user install/uninstall
  scripts, GitHub CI and tagged release workflows, optional Authenticode
  signing, provenance attestations, issue templates, checksums, and release
  documentation.
- Application-defined zoom, brush, crop, and design-tool cursor handles cause
  the overlay to yield automatically instead of drawing a second arrow.
- Version 7.1.5 recognizes the newer Windows 11 `ShellHost` process and uses
  the DPI-aware native fallback throughout the Quick Settings flyout.
- Version 7.1.6 fixes stacked Start/WinX menus and non-arrow Shell states,
  introduces the new minimalist icon and banner, and redesigns Settings with a
  warm Japanese-minimal layout.
- Version 7.1.7 adds a native themed fallback for the Windows secure desktop
  and the persistent Ctrl+Alt+Tab task switcher, with automatic cursor-scheme
  backup and recovery.
- Version 7.1.8 activates that fallback from the Windows desktop-switch event,
  fixing the security screen retaining the already-hidden system cursor.
- Version 7.1.9 expands anchored inertia strength to 5× while preserving the
  previous response below 1.5× and keeping the hotspot fixed.
- Version 7.2.0 fixes pointer disappearance over elevated/admin windows (UIPI)
  and Task Manager, adds single-instance protection, fixes cursor-handle leaks
  and slider debounce stutter, introduces adaptive idle sleep and fullscreen
  auto-yield, rewrites anti-collapse vertex inertia and radial stretch, and adds
  subtle tactile click feedback across all cursor states plus an in-app
  Interactive Playground.
- Each preset remembers its own edited parameters across switches and restarts;
  Restore Current Preset resets only the selected profile.
- Press colors now use animated accent-to-click gradients, and Cut Arrow uses a
  centered, symmetric left-press contraction.
- The Start menu, taskbar, and notification area use a static system fallback
  whose shape, stroke, color, and size follow the active theme.
- Vibe Minimal, Cut Arrow, Soft Dot, and Windows Classic presets. The internal
  `NeonTrail` identifier remains only for compatibility with older themes.
- Stage 4 redraws those presets as V Mark, Cut Arrow, and Soft Dot while
  retaining the existing JSON preset identifiers for compatibility.
- Graphical settings window with live parameter updates.
- Native spectrum color pickers and an opt-in Windows login startup switch.
- Automatic user-settings persistence.
- Versioned JSON theme import and export.
- One-click restore to the Vibe Minimal defaults.
- Optional native Windows cursor hiding with protected-Shell fallback.
- Global `Ctrl+Alt+M` emergency toggle that restores the Windows cursor.
- Optional on-screen renderer diagnostics.
- Configurable refresh cap, stroke width, spring parameters, inertia, color,
  and size.
- System tray controls for pausing and exiting.
- No process injection or mouse-event interception; protected Shell surfaces
  use an optional, reversible system-cursor fallback.

## Requirements

- Windows 10 or Windows 11, x64.
- .NET 8 SDK to build.
- The self-contained Windows x64 release does not require a separate .NET
  Desktop Runtime installation.
- Framework-dependent developer builds require the .NET 8 Desktop Runtime.

## Install or run

For the self-contained Windows x64 release:

1. Extract the ZIP before running it.
2. Run `MorphCursor.exe` directly for portable use, or double-click
   `Install.cmd` for a per-user installation.
3. Exit older MorphCursor versions from the tray before upgrading.

The installer writes only to the current user's profile, adds a Start menu
shortcut, and registers an entry in Windows installed apps. `Uninstall.cmd`
removes the application while preserving personal presets by default.

## Build and run

```powershell
dotnet build MorphCursor.sln
dotnet run --project src/MorphCursor.App/MorphCursor.App.csproj
```

The settings window opens when MorphCursor starts. Close it to keep the cursor
running in the notification area; double-click the tray icon to open it again.
Use `--start-minimized` when you do not want the settings window to appear.

The bundled `settings.json` provides first-run defaults. Changes from the
settings window are saved automatically to:

```text
%LOCALAPPDATA%\MorphCursor\settings.json
```

Per-preset edited values are stored separately in:

```text
%LOCALAPPDATA%\MorphCursor\preset-profiles.json
```

## Configuration

```json
{
  "preset": "VibeMinimal",
  "baseStyle": "Chevron",
  "refreshRate": 144,
  "followFrequency": 24,
  "dampingRatio": 0.94,
  "cursorSize": 0.74,
  "accentColor": "#7CE4C5",
  "rightClickColor": "#FF8E7B",
  "strokeWidth": 2.0,
  "linkStyle": "Circle",
  "hideNativeCursor": true,
  "shellCursorFallback": true,
  "autoStart": false,
  "animationRevision": 3,
  "transitionSpeed": 9,
  "velocityStretchStrength": 0.22,
  "inertiaSpeed": 12,
  "showDiagnostics": false
}
```

Invalid or extreme values are clamped to safe ranges at startup.
Link states use the minimal circle design. Legacy themes containing
`"linkStyle": "Hand"` are accepted and normalized to `Circle`.

Exported theme files use a versioned wrapper:

```json
{
  "schemaVersion": 1,
  "name": "VibeMinimal Custom",
  "settings": {
    "preset": "VibeMinimal",
    "refreshRate": 144,
    "strokeWidth": 2.0
  }
}
```

Import validates the schema and clamps all numeric values before applying the
theme. Imported themes are also saved as the active user configuration.

When `hideNativeCursor` is enabled, MorphCursor uses transparent system cursors
on the normal desktop so only the animated overlay remains visible. When
`shellCursorFallback` is enabled, MorphCursor hides its overlay and uses a
static theme-matched system cursor over the Windows Start menu, taskbar, and
notification area, including task-icon thumbnail previews. The fallback cursor
is rebuilt when cursor size, stroke, color, preset, or target-monitor DPI
changes. Hidden and protected-Shell cursor modes switch directly, without
restoring the default Windows arrow between them.

When an application supplies a non-standard native cursor, MorphCursor hides
its overlay and leaves that cursor visible. This prevents web zoom cursors and
design-tool brush, pen, crop, or canvas cursors from being covered.

When `autoStart` is enabled, MorphCursor registers the current executable under
the current user's Windows login startup list and launches with
`--start-minimized`. Moving the executable later requires opening it once from
the new location so the registration can be refreshed.

Press `Ctrl+Alt+M` at any time to pause MorphCursor and immediately restore the
Windows cursor scheme. Press it again to resume. The scheme is also restored on
normal exit, process exit, and handled application failures; the next launch
performs an additional recovery reload.

## Safety and game compatibility

MorphCursor is an external desktop overlay. It does not inject into DirectX,
OpenGL, or Vulkan processes and is not intended to bypass anti-cheat software.
It should be paused for exclusive-fullscreen or protected applications that do
not cooperate with desktop overlays.

## Roadmap

1. Validate cursor tracking, state detection, and overlay behavior.
2. Validate richer state transitions, velocity response, click animation, and
   the first three presets.
3. Add the settings window, theme editor, and theme import/export. (Preview
   complete.)
4. Redraw the presets, add native-cursor hiding, protected-Shell switching, and
   an emergency recovery shortcut. Add 144 Hz scheduling, adjustable strokes,
   preset-specific press motion, spectrum color selection, and login startup.
   Add continuous state morphing, Windows Classic Dynamic, size-aware Shell
   fallback cursors, distinct Wait/App Starting motion, semantic state-pair
   transitions, application-cursor yielding, and per-preset memory.
   (Stage 4.5 preview complete.)
5. Add topology-aware Arrow-to-Link geometry and hotspot-anchored visual
   inertia with per-preset strength and speed. Continue with multi-monitor/DPI
   hardening, installer polish, CI, and signed release artifacts.
   (Stage 5.0 preview complete.)
6. Finish two-dimensional inertia direction, Shell/Open With compatibility,
   centered busy-line motion, Soft Dot migration, self-contained packaging,
   and per-user install/uninstall. (Stage 6 complete.)
7. Prepare the public repository with CI, tagged release automation, optional
   certificate signing, provenance attestation, checksums, issue templates,
   changelog, support policy, and security policy. (Stage 7 complete.)

Version 7.1 removes the trail renderer and all trail controls from the product.
Legacy theme keys are ignored during import for compatibility.

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for design details.

## License

[MIT](LICENSE)

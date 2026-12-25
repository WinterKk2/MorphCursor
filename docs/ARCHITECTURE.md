# MorphCursor architecture

[English](ARCHITECTURE.md) | [简体中文](ARCHITECTURE.zh-CN.md)

## Goals

- Preserve Windows as the source of truth for pointer position and hit testing.
- Render cursor visuals independently without consuming clicks or focus.
- Keep input observation lightweight and keep rendering off input callbacks.
- Restore the user's environment after a normal exit or a crash.
- Make motion and appearance data-driven so themes do not require recompilation.

## Stage 4.1 preview

```text
GetCursorInfo / GetAsyncKeyState
               |
               v
        CursorTracker
               |
               v
       CursorSnapshot
               |
       PointerFinder + SpringMotion + FramePacer
               |
               v
  Click-through WPF overlay
```

The preview uses a high-resolution background timer to schedule the cursor loop
independently of WPF's display-composition callback. A two-hertz scheduling
headroom offsets Windows timer and dispatcher jitter; the display compositor
still determines physical presentation. The small moving overlay avoids
invalidating a full virtual desktop on every pointer update.

Cursor-state changes use a shared vertical-spine morph instead of opacity
cross-fades where a line-based topology is appropriate. The outgoing shape
folds, squeezes, or rotates into one vertical line; the incoming state reverses
that geometry. Chevron keeps its tilted base
silhouette as one continuous equal-leg path, retracts only the pressed rear
endpoint, folds both legs together, and then rotates to the spine. Cut Arrow
and Windows Classic squeeze their polygons, while Soft Dot stretches into a
thin vertical capsule. Wait is one rotating radial line. App Starting retains
the active base pointer and adds a smaller rotating line at its upper-right.
Click pulses are no longer rendered.

Stage 4.5 adds a semantic transition router before the spine fallback:

- Soft Dot and Link share a radial expansion/contraction.
- Arrow and other radial states contract to a seed and expand as a ring.
- Link, Crosshair, and Forbidden retain their ring while arms or slashes morph.
- Arrow and App Starting keep the base pointer and add/remove the busy line.
- Wait and App Starting move and resize the same rotating line while the base
  pointer grows or retracts.
- Resize directions rotate along the shortest angle.
- Text, Wait, and unrelated line-topology states continue using the vertical
  spine because it remains the clearest common geometry.

Stage 5.0 replaces the Arrow-to-Link seed contraction with preset-specific
geometry:

- Chevron samples its two legs into one continuous path, bends that path into
  an open circular arc, and then closes the remaining gap.
- Cut Arrow and Windows Classic sample their polygon perimeter into a fixed
  number of points and continuously map those points onto a circle. Their
  interior fill scales into the hotspot instead of fading.
- Soft Dot expands its outer radius while the filled center contracts to zero.
- Reverse transitions reuse the same geometry in reverse, so no opacity swap
  or midpoint image replacement is involved.

The Stage 5.0 visual-inertia model is a bounded, under-damped second-order
response driven by observed cursor velocity. Its output controls only a
directional transform centered on the rendered hotspot. The operating-system
pointer coordinates, overlay hit-test behavior, and application input stream
are never modified. A zero-velocity target lets the shape settle with a small
rebound after movement stops. Presets store both inertia strength and response
speed.

Version 7.1.4 models the hotspot explicitly as a fixed mechanical anchor. The
spring target is a lag vector opposite pointer travel. A signed rank-one drag
matrix weights displacement by distance along the cursor body: the hotspot maps
to itself exactly, while rear geometry moves farther in the lag direction. This
removes the sign ambiguity of axis scaling and avoids using rotation as a proxy
for directional drag. Full response is reached near 900 px/s so ordinary motion
remains visible. The strength range extends to 5×; the former 1.5× setting
still produces the same 12 px full-speed drag, while 5× reaches approximately
21.9 px without moving the hotspot. The strongest
configuration is capped at 12 pixels.

Stage 6 adds a bounded direction lean after the velocity-aligned stretch. The
lean angle is derived from the full two-dimensional inertia vector and applied
around the same hotspot, so the silhouette reacts to direction changes without
moving the system pointer. Dot and radial states retain direction-aligned
stretch because rotation would be visually meaningless for a circle.

Wait and App Starting use the supplied anchor as the exact midpoint of their
rotating line. The two endpoints are symmetric around that point, removing the
previous orbit around one edge.

Protected Shell classification also recognizes dedicated `OpenWith` and
`OpenWithHost` processes plus Explorer-hosted window classes containing
`OpenWith`. These surfaces use the same DPI-aware native fallback as Start and
taskbar surfaces.

Version 7.1.5 also classifies the newer Windows 11 `ShellHost` process as a
protected Shell flyout host. Quick Settings therefore receives the same
DPI-aware native fallback as taskbar, Start, preview, and Open With surfaces.

Version 7.2.0 adds:
- **Elevated window (UIPI) & fullscreen auto-yield**: Detects higher-integrity
  windows and `Taskmgr` via lightweight token inspection, plus exclusive or
  borderless fullscreen foreground apps, yielding cleanly so the pointer never
  disappears underneath privileged windows.
- **Adaptive idle sleep**: Releases `timeBeginPeriod(1)` and drops to a 16 ms
  zero-redraw polling tier once motion settles for 120 ms, and fully stops the
  timer loop when paused via `Ctrl+Alt+M`.
- **Single-instance coordination & anti-collapse vertex inertia**: Prevents
  multi-instance cursor-hook conflicts with a named mutex, replaces the rank-1
  collapse matrix with Euclidean-distance vertex drag and radial area-preserving
  stretch, and adds click-anchor snap plus subtle state-specific tactile cues.

## Finding the pointer

PointerFinder samples positions in DIPs before the follow spring. It checks for four distinct reversals along the main axis within 560 ms, rejecting loops with significant perpendicular travel. Scale increases linearly with filtered speed until it reaches the chosen cap at 3000 DIP/s. JellyMotion computes stretch and compression separately. After about 800 ms of continued reversals, FinderStars emits stars from a fixed pool.

During the gesture, the overlay stays anchored to the Windows hotspot and expands beyond its usual 256 × 256 bounds as needed. FinderInterrupt temporarily subscribes to Raw Input to detect a button or key press without storing key identities or consuming the input. A press stops star emission, ends the subscription and initiates a 150 ms return. The Settings preview feeds simulated positions into the same detector and renderer.

For IME candidates, the detector checks the window under the pointer and its root for a known text input host or a candidate-specific window class. Ordinary editors, generic IME helpers and XAML controls keep their animations. The search beneath the overlay skips windows cloaked by DWM.

## Static pointers and recovery

Fullscreen yield and manual pause keep a static themed pointer. ShellCursorAnimator shares rendering and shake state with the overlay for Shell arrows and links. Native frames are the default. The optional UIAccess display helper must acknowledge its first frame before the native cursor is hidden. Only Arrow, Hand and IBeam need temporary registry paths. Resuming the overlay resets its position and velocity at the current hotspot.

The recovery process opens the owner process handle before signaling readiness. A backup records the session ID, original registry values, types and missing entries. The owner restores on normal exit. After owner termination the guard only consumes the matching backup. A mutex serializes recovery with a fast restart. If both processes stop, startup recovers the remaining backup.

Follow profiles pair frequency and damping. Soft uses 18 / 1.00, Balanced 24 / 0.86 and Responsive 28 / 0.94. Old settings and imported themes select the nearest frequency, with ties going to Balanced.

## In-app updates

Embed the versioned release notes with the EXE. Write bold-titled bullets under the level-three 本版更新 heading. The new process schedules a modeless summary only after signaling Running. Settings can reopen it offline.

The updater accepts only stable release metadata and the expected Windows x64 ZIP from WinterKk2/MorphCursor. It checks the size, GitHub SHA-256 digest and embedded product version, extracts only the single-file executable and uses a same-directory replacement. Automatic installation is controlled by `auto-update.enabled` outside theme data.

The successor signals Ready after loading. The owner yields the overlay, theme and single-instance mutex before signaling Take. The successor claims the cursor backup under its own guard and confirms Running after initialization. On failure, the old owner renames the mapped backup into place and resumes. The last successful upgrade retains `MorphCursor.previous.bak`.

## Distribution and release

The Stage 6 package targets `win-x64` as a self-contained single-file
application. The per-user installer copies the package to
`%LOCALAPPDATA%\Programs\MorphCursor`, creates a Start menu shortcut, and adds
an uninstall entry without requiring administrator rights. Personal settings
remain in `%LOCALAPPDATA%\MorphCursor` and are preserved by default.

Stage 7 GitHub workflows build and test every change. Version tags additionally
publish the self-contained ZIP, SHA-256 checksum, and build-provenance
attestation. Authenticode signing is conditional on protected certificate
secrets; local and unsigned builds are never labeled as signed.

## Target architecture

```text
Win32 cursor state -----> state machine -----> animation graph
Raw Input (buttons) ----/                         |
UI Automation (later) ---------------------------/
                                                   |
                                                   v
                         Direct2D + DirectComposition renderer
                                                   |
                             per-monitor transparent overlay windows
```

The settings application will communicate with the renderer through immutable
configuration snapshots. The renderer must remain usable when the settings
window is closed.

## Threading rules

- The input observer records small immutable snapshots only.
- The render thread owns visual state and GPU resources.
- Configuration changes are swapped atomically between frames.
- File I/O, theme parsing, and UI Automation never run in an input callback.

## Native cursor visibility

Stage 4 installs transparent standard cursors while the overlay is active:

- Normal-exit restoration and startup recovery.
- A global `Ctrl+Alt+M` emergency hotkey and tray exit command.
- Theme-matched fallback cursors for the Windows Start menu, taskbar,
  notification area, and task-icon preview flyouts.
- Fallback cursor canvases and hotspots scale with both the live cursor-size
  setting and the DPI of the protected Shell window under the pointer.
- Application-defined cursor handles bypass the overlay so native zoom, brush,
  pen, crop, and canvas visuals remain unobstructed.

## Preset profiles

The active flattened settings remain in `settings.json`. Edited values for all
four presets are stored in `preset-profiles.json`. Switching presets remembers
the outgoing snapshot and loads the saved incoming snapshot while carrying
global behavior flags such as native hiding, Shell fallback, startup, and
diagnostics. Resetting restores only the active preset's catalog defaults.

`ShowCursor` is not used as a global hiding mechanism because its display
counter is easy to unbalance and applications may reset cursor visibility.

## Out of scope

- Rendering injection into games.
- Anti-cheat bypasses.
- Secure desktop, sign-in screen, or UAC desktop overlays.
- Replacing application hit testing or synthesizing pointer movement.

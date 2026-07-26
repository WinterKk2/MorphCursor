# Stage 1 review

Date: 2026-07-26

## Delivered

- A Windows desktop solution split into application and reusable core projects.
- A topmost transparent overlay with click-through and no-activation styles.
- Global cursor position, visibility, button, and standard `HCURSOR` detection.
- Visual states for arrow, link, text, crosshair, wait, forbidden, move, and
  resize cursors.
- Spring following, a short fading trail, and press feedback.
- JSON configuration for refresh cap, motion, trail, size, and accent color.
- Tray commands to pause/resume the overlay and exit.
- A reversible system-cursor fallback for protected Start and Search surfaces.
- MIT license, contribution notes, architecture notes, and Git initialization.

## Safety behavior

- The native cursor remains visible and becomes the theme-matched fallback on
  protected Windows Shell surfaces.
- No global mouse hook is installed.
- No input is intercepted or synthesized.
- Only when `shellCursorFallback` is enabled, the standard arrow, hand, and
  text roles are replaced in memory while MorphCursor is running. Windows
  reloads the user's configured scheme when the app exits.
- No process or graphics API injection is used.
- The program runs without administrator privileges.

## Automated validation

| Check | Result |
|---|---|
| Release solution build | Pass, 0 warnings and 0 errors |
| Configuration clamping | Pass |
| Invalid color fallback | Pass |
| Spring convergence | Pass |
| Long-frame stability | Pass |
| Overlay startup and timed shutdown | Pass, exit code 0 |

## Manual acceptance checklist

Run `MorphCursor.exe`, then check:

1. A mint-colored companion pointer follows the native pointer.
2. Hovering a web link changes it to a ring.
3. Hovering editable text changes it to an I-beam.
4. Pressing the primary mouse button shrinks it and shows a pulse.
5. The overlay never prevents clicking or steals keyboard focus.
6. Pause and Exit work from the MorphCursor tray icon.

## Known prototype limitations

- Rendering is the WPF validation renderer, not the planned
  Direct2D/DirectComposition renderer.
- The native cursor intentionally remains visible. Start and Search can show
  the static themed fallback, but desktop-window animation cannot cross the
  protected Shell composition layer.
- Mixed-DPI multi-monitor behavior has not been hardened.
- Animated transitions between shapes are not implemented yet; states switch
  immediately.
- Theme presets and the settings window belong to later stages.
- The app has not been tested in exclusive-fullscreen games or protected
  surfaces.

## Proposed Stage 2

Stage 2 should begin only after manual acceptance:

1. Introduce an animation graph with interpolated state transitions.
2. Add velocity-driven stretch and configurable click pulses.
3. Add a renderer abstraction and benchmark the prototype at common refresh
   rates.
4. Implement the first three presets: Vibe Minimal, Neon Trail, and Soft Dot.
5. Add an on-screen diagnostics panel for frame time and detected cursor state.
6. Decide from measured frame time whether to replace the WPF surface
   immediately with Direct2D/DirectComposition or defer it one iteration.

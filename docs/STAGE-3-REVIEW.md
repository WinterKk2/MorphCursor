# Stage 3 review

Stage 3 turns the interaction prototype into a configurable desktop preview.
It keeps the Stage 2.1 rendering behavior and adds a graphical control surface,
persistent user settings, and portable theme files.

## Included

- A dark WPF settings window that opens on startup.
- Tray-menu and tray-icon double-click shortcuts for reopening settings.
- Live controls for:
  - preset and link-pointer style;
  - refresh-rate cap, follow speed, and damping;
  - size, trail count, trail fade time, stretch, and transition speed;
  - left-click color, right-click color, pulse timing, pulse size, and glow;
  - Shell fallback and renderer diagnostics.
- A 350 ms debounced autosave to
  `%LOCALAPPDATA%\MorphCursor\settings.json`.
- Atomic settings replacement to avoid leaving a partial JSON file.
- Versioned JSON theme import/export with validation and safe-range clamping.
- Restore-defaults action with confirmation.
- `--start-minimized` for tray-only startup.

## Validation

- Release solution build: passed with zero warnings and zero errors.
- Core smoke tests: 12 of 12 passed.
- Theme tests cover round-trip serialization, unsafe-value normalization, and
  unsupported-schema rejection.
- Headless rendering regression:
  - Vibe Minimal: 0.483 ms average per simulated frame;
  - Neon Trail: 0.668 ms average per simulated frame;
  - Soft Dot: 0.612 ms average per simulated frame;
  - validation ceiling: 4.000 ms;
  - stationary trail clearing: passed;
  - distinct left/right click pulses: passed.

Measurements are from the local validation machine and are intended as a
regression signal, not a universal performance guarantee.

## Review checklist

1. Launch `MorphCursor.exe`; the settings window should open.
2. Move the size, trail-fade, refresh-rate, and click-effect sliders and verify
   that the desktop cursor changes immediately.
3. Switch among all three presets and between Circle and Hand.
4. Close the window, double-click the tray icon, and verify it reopens.
5. Exit and relaunch; the last settings should be restored.
6. Export a theme, restore defaults, then import the theme and verify the
   custom values return.

## Known boundaries

- This remains a framework-dependent preview and requires the .NET 8 Desktop
  Runtime.
- The overlay does not inject into games or protected processes.
- Shell fallback cursors are static Windows cursors; animation remains in the
  desktop overlay.
- Multi-monitor and DPI hardening, installer/auto-start, crash recovery, CI,
  signing, and release automation remain Stage 4 work.

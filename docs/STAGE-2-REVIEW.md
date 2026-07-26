# Stage 2 review

Date: 2026-07-26

## Delivered

- Smooth cross-faded transitions between cursor states.
- Velocity-directed stretch with a configurable maximum strength.
- Smoothed press compression and expanding click pulses.
- Configurable transition speed, pulse duration, pulse size, and glow.
- Three runtime presets:
  - Vibe Minimal
  - Neon Trail
  - Soft Dot
- Tray preset selection with immediate visual updates.
- Optional on-screen diagnostics showing preset, cursor state, effective FPS,
  and update time.
- A headless WPF render benchmark that does not create a window or replace
  system cursors.

## Headless render benchmark

The benchmark records and rasterizes 600 animated frames per preset at
400 × 300. It cycles arrow, link, text, and crosshair states while exercising
motion stretch, trail, state transitions, and click pulses.

| Preset | Average render time | Allocated per frame |
|---|---:|---:|
| Vibe Minimal | 0.459 ms | 3,443 B |
| Neon Trail | 0.607 ms | 4,920 B |
| Soft Dot | 0.534 ms | 3,104 B |

The slowest preset remains below the provisional 4 ms budget. This benchmark
does not measure DWM composition latency or high-refresh multi-monitor behavior,
so it supports keeping the WPF renderer for this interaction review but does
not cancel the planned Direct2D/DirectComposition evaluation.

## Manual acceptance checklist

1. Use the tray menu to switch between all three presets.
2. Move quickly and slowly to compare velocity stretch.
3. Hover links and text fields to inspect state transitions.
4. Click repeatedly to inspect press compression and expanding pulses.
5. Enable `Show diagnostics` and compare displayed FPS with the monitor.
6. Confirm Start and Search still display the static Shell fallback.
7. Exit and confirm the original Windows cursor scheme is restored.

## Known limitations

- State transitions use geometry cross-fading and scale interpolation rather
  than point-for-point SVG path morphing.
- Preset and tray changes are runtime-only; the settings editor and persistence
  belong to the next stage.
- Start and Search use static system-cursor fallback shapes because ordinary
  desktop animation cannot cross the protected Shell composition layer.
- The current renderer remains a transparent WPF layered window.


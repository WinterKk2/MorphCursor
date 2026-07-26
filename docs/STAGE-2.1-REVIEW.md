# Stage 2.1 review

Date: 2026-07-26

## Feedback addressed

- Trail samples now have a time-based lifetime. They continue aging while the
  pointer is stationary and are removed after `trailFadeDuration`.
- Left and right buttons are observed independently.
- Left click compresses the pointer and emits a circular accent pulse.
- Right click slightly enlarges and rotates the pointer, then emits a
  differently colored rotating-diamond pulse.
- The three validation presets use smaller default cursor scales:

| Preset | Previous scale | Stage 2.1 scale |
|---|---:|---:|
| Vibe Minimal | 1.00 | 0.72 |
| Neon Trail | 1.08 | 0.78 |
| Soft Dot | 1.18 | 0.82 |

The cursor artwork itself remains prototype geometry and will be redrawn during
the later visual-design stage.

## Verification

- Release build: 0 warnings and 0 errors.
- Core smoke tests: 9 passed.
- Stationary trail cleanup: passed.
- Distinct left/right pulse channels: passed.

The headless benchmark records and rasterizes 600 animated frames per preset:

| Preset | Average render time | Allocated per frame |
|---|---:|---:|
| Vibe Minimal | 0.539 ms | 3,611 B |
| Neon Trail | 0.726 ms | 5,165 B |
| Soft Dot | 0.626 ms | 3,508 B |

The first lifetime-fade implementation used an opacity group for every trail
sample and made Neon Trail exceed the provisional budget. Stage 2.1 replaces
those groups with cached opacity brushes; the optimized result is again well
below the 4 ms limit.

## Manual acceptance

1. Move the pointer, stop, and confirm every trail sample fades away.
2. Left-click and confirm the inward compression plus circular pulse.
3. Right-click and confirm the outward/rotating response plus diamond pulse.
4. Switch all three presets and confirm their default sizes are more restrained.
5. Exit and confirm the original Windows cursor scheme is restored.


# Changelog

## 7.1.5

- Recognize Windows 11 `ShellHost` surfaces as protected Shell flyouts.
- Restore the DPI-aware native fallback cursor over Quick Settings instead of
  leaving the hidden system cursor underneath the Shell composition layer.
- Add regression coverage for `ControlCenterWindow` and its composition bridge.

## 7.1.4

- Increase ordinary-speed anchored drag so it remains visibly animated below
  fast flick speeds.
- Reduce the full-response speed from 1,800 px/s to 900 px/s.
- Increase the inertia-strength range from 0–0.75 to 0–1.5.
- Raise the configurable full-strength drag ceiling to 12 px.
- Add a regression test requiring visible tail displacement at 600 px/s.

## 7.1.3

- Replace rotational inertia and unsigned directional scaling with a signed,
  hotspot-preserving drag matrix.
- Move geometry opposite pointer travel in all four cardinal directions.
- Weight drag by distance along the cursor body so the hotspot remains fixed
  while the rear geometry moves more strongly.
- Cap full-strength drag at five pixels and keep the spring rebound.
- Add explicit four-direction and hotspot-invariance tests.

## 7.1.2

- Treat the live pointer hotspot as a fixed visual anchor.
- Drive inertia with a spring-smoothed lag vector opposite pointer travel.
- Derive cursor-body swing from two-dimensional torque around the hotspot.
- Scale swing with the existing inertia-strength control and cap it at seven
  degrees.
- Add tests for lag direction, reversal, bounded amplitude, rebound, and rest.

## 7.1.1

- Add a minimal dark-and-mint MorphCursor application icon to the Windows EXE,
  settings window, and notification-area icon.
- Add reproducible SVG and ICO icon sources.
- Add Simplified Chinese README, contribution guide, security policy, support
  guide, and architecture documentation with language switches.

## 7.1.0

- Remove trail rendering, trail resources, trail settings, preset trail values,
  and trail-specific benchmark logic.
- Continue accepting older theme files; obsolete trail keys are ignored and
  omitted when the theme is exported again.
- Rename the current open-source delivery artifacts to 7.1.0.

## 7.0.0

- Make visual inertia lean with two-dimensional movement direction while
  keeping the pointer hotspot fixed.
- Use the native fallback cursor over Windows Open With surfaces.
- Rotate Wait and App Starting lines around their own midpoint.
- Increase the Soft Dot default size and migrate the previous untouched value.
- Add a self-contained Windows x64 release path and per-user installer.
- Add GitHub CI, tagged release packaging, optional Authenticode signing,
  provenance attestation, issue templates, and release checksums.

## 5.0.0

- Replace Arrow-to-Link opacity swaps with preset-specific geometric morphs.
- Add adjustable, per-preset visual inertia strength and response speed.

## 4.5.0

- Add semantic state-pair transitions, application-defined cursor yielding,
  per-preset settings memory, taskbar-preview fallback, and DPI-aware system
  cursor sizing.

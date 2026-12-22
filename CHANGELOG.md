# Changelog

## 7.2.4

- Extend the themed Shell fallback to Windows Search (Win+S), including
  child windows of SearchHost. See [#1](https://github.com/WinterKk2/MorphCursor/issues/1).
- Recognize Explorer's Xaml_WindowedPopupClass Win+X menu on Windows 11.
  Yield to the themed native pointer if the hit-tested menu is absent
  from the desktop stack at the pointer, even when Start is also absent.
  Standalone desktop popups retain the animated pointer.

## 7.2.3 (local preview)

- Recheck Start visibility while hovering the same Explorer popup and
  account for Start windows omitted from desktop-window enumeration.
- Keep standalone Win+X menus animated and retain the Win+S fix.

## 7.2.2 (local preview)

- Use the native Shell fallback on the Windows 11 Win+S search panel,
  including child windows hosted under SearchHost. This keeps regular
  browser windows and unrelated WebViews on the animated cursor.
- Preview builds use separate settings and leave the installed app's
  startup registration alone.

## 7.2.1

- Merge composite stroke paths (`Text` I-beam with serifs, `Forbidden`,
  `Crosshair`, `Resize`, and `Move`) into unified `StreamGeometry` layers so
  the dark outer outline never slices across intersections.
- Fix text-selection cursor reverting to the Windows default arrow/drag cursor:
  prevent `FullscreenDetector` from misclassifying maximized borderless apps
  (e.g. Electron/Chromium), ensure `SystemCursorModeService.ApplyHidden`
  reinstalls transparent cursors after `ReloadSystemScheme`, and suppress
  unintended internal OLE drag-drop in the Settings playground textbox.
- Restore and upgrade the selectable **Link Cursor Style** (`Circle` / `Hand`)
  in Settings and tray menu, featuring a sculpted fingertip-anchored hand
  silhouette, smooth geometric morph transitions from every preset/state,
  matching static fallback cursors, and tactile left/right/middle click feedback.

## 7.2.0

- Fix pointer disappearance over elevated/admin windows (UIPI) and Task Manager
  (`Taskmgr`) by detecting higher-integrity target processes and seamlessly
  switching to the DPI-aware static theme cursor set.
- Fix single-instance coordination with a named mutex and activation event so
  launching a second instance focuses the existing settings window instead of
  causing cursor hook conflicts.
- Fix `LoadCursorFromFile` handle leak and optimize `.cur` generation using
  `Bitmap.LockBits`, plus 220 ms debounced secure-desktop cursor sync so slider
  dragging remains silky smooth without flickering.
- Add adaptive idle sleep (`16 ms` lightweight polling with `timeEndPeriod(1)`
  release) when the pointer and animations have settled, and completely stop the
  timer loop when paused via `Ctrl+Alt+M`.
- Fix mixed-DPI monitor transitions by resolving per-monitor DPI via
  `MonitorFromPoint` + `GetDpiForMonitor` and syncing overlay bounds cleanly.
- Rewrite anchored visual inertia with Euclidean-distance leverage and
  anti-collapse bounds so `5.0×` southeast flicks never flatten the cursor or
  thin out strokes; add area-preserving radial stretch for `SoftDot`, `Link`,
  `Crosshair`, and `Forbidden`.
- Add seamless state transition reversal on rapid hover-out, continuous
  `Link <-> Text` and `Arrow <-> Help` morphs, `IDC_HELP` and middle-button
  support, micro-serif `Text` beam with gentle horizontal sweep tilt, `Link`
  click core contraction, `Resize` drag tension, `Forbidden` horizontal damped
  shake, release rebound pulse, and optional click anchor snap (`ClickAnchorSnap`).
- Add fullscreen application/game auto-yield (`PauseInFullscreen`) and a
  built-in **Interactive Playground** card inside Settings.

## 7.1.9

- Expand the anchored inertia strength control from 1.5× to 5×.
- Preserve the existing response throughout the former 0–1.5 range while
  allowing values above 1.5 to keep increasing the rendered drag amplitude.
- Raise maximum visual displacement from 12 px at 1.5× to approximately
  21.9 px at 5× without moving the cursor hotspot or application hit testing.
- Display the inertia value with an explicit multiplication sign and add
  regression coverage for the expanded range.

## 7.1.8

- Correct the secure-desktop fallback after testing showed that the Windows
  security screen kept the already-hidden system cursor instead of reloading
  the configured theme files.
- Listen for `EVENT_SYSTEM_DESKTOPSWITCH`, identify the active input desktop,
  and install the themed native cursor as soon as Winlogon becomes active.
- Restore transparent system cursors when Windows returns to the interactive
  Default desktop so the high-refresh overlay can resume without duplication.
- Verify desktop-switch hook registration in the native cursor probe.

## 7.1.7

- Add a native themed cursor fallback for the Windows secure desktop opened by
  Ctrl+Alt+Delete, where ordinary transparent overlay windows cannot render.
- Preserve the user's Arrow, Hand, and IBeam cursor registry values before
  enabling the fallback and restore them when MorphCursor is paused or exits.
- Recover an unfinished cursor-scheme backup automatically after an unclean
  shutdown.
- Recognize classic and Windows 11 Ctrl+Alt+Tab task-switcher surfaces as
  protected Shell UI and yield to the native fallback.

## 7.1.6

- Replace the application, settings-window, tray, and repository artwork with
  the new minimalist MorphCursor icon and banner.
- Use the PNG artwork for the WPF settings-window icon because Windows Imaging
  Component cannot decode the supplied multi-frame ICO in XAML.
- Redesign the settings window around the new Japanese-minimal visual language:
  warm paper tones, black hairlines, mint accents, generous spacing, and a
  focused two-column editor layout.
- Replace the framed header bitmap with a transparent XAML-drawn logo mark and
  match the window canvas to the artwork's warm `#F9F6F3` background.
- Restore the complete Windows cursor scheme before applying themed Shell
  arrow, link, and text cursors so every non-arrow state remains visible.
- Exclude MorphCursor's own click-through overlay from Shell hit testing and
  continue through the HWND Z order to the real window below the pointer.
- Detect when a visible Start menu is stacked with an Explorer-hosted `#32768`
  Start-button pop-up menu.
- Restore the DPI-aware native fallback cursor only for that overlapping Shell
  composition state.
- Keep third-party pop-up menus outside this Shell-specific fallback rule.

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

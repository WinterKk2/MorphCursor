# Changelog

## 7.3.10

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.10)

- 新增可选的 **Rust 重构测试版（Beta）**通知：检测到 GitHub 发布 `R1.x` 预发布版时，以不抢焦点的小弹窗告知用户，可自由选择下载独立目录的 Beta 体验，或继续留在正式版且不再重复提示同一版本。
- 适配 Windows 放大镜（全屏、镜头、停靠模式），开启「截图与录屏时隐藏指针」时自动走系统指针路径由放大镜原生清晰放大。
- 识别 Windows RDP 远程桌面与 UU 远程活动窗口并自动交还原生指针，同时加入坐标跳变保护；增强鼠标按键边沿检测，改善高权限/管理员窗口快速点击偶发漏响应问题。
- Added an optional non-intrusive notice for **Rust-rewritten Beta test releases (`R1.x`)**, letting users try the isolated side-by-side Beta or stay on stable without repeated prompts.
- Added Windows Magnifier detection (full-screen, lens, docked) to keep the cursor visible and sharply magnified even with capture exclusion enabled.
- Added automatic native-cursor yield for Windows RDP and active UU Remote windows with coordinate-jump protection, plus button edge detection for rapid clicks over elevated windows.

## 7.3.9

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.9)

- 新增完整中英文界面一键切换（覆盖设置页、托盘、统计与更新说明），修复窄窗口导航与控件裁切。
- 键盘动效新增「蓄力」与「连续冒出」（2–24 次/秒）两种按住模式；键帽支持加速蓄力高弹，飞散字符新增随机初速、脱落闪亮碎片、两段式蓄力（速度封顶 4000 DIP/s、存在时间最高 3 秒）与屏幕边缘反弹。
- 新增「截图与录屏时隐藏指针」开关（默认开启，适配 PixPin 等截图软件）；寻找指针支持放大后保持时长（定时或移动后平滑缩小）与眩晕星星余韵。
- 改进 Win+Tab 任务视图指针显示、静态主题后台/忙碌短线样式、Magpie Experimental 超分识别及兼容层桌面检测。
- Added full Simplified Chinese / English UI switching and responsive narrow-window layouts.
- Added Charge and Auto-repeat (2–24 /s) keyboard hold modes, charged keycap jumps, randomized scattered glyphs with shed sparkling debris, two-stage charging (up to 4000 DIP/s and 3s lifetime), and monitor-edge bouncing.
- Added toggleable screenshot/capture exclusion (on by default for tools like PixPin), configurable shake-to-find hold duration (timed or until moved with smooth shrink), and dizzy star afterglow.
- Improved Win+Tab cursor continuity, static theme busy/background start frames, Magpie Experimental detection, and compatibility-layer desktop checks.

## 7.3.8

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.8)

- 设置页按需展开细节，键鼠动效集中管理，使用统计首次开启后显示图表。
- 改进开始菜单等系统界面的动画恢复、指针大小、原生指针重叠和超分避让。修复 Win 键重复触发和切换显示层时键帽中断。
- 键盘动效默认关闭。开启后默认显示真实按键，关闭显示后会保留选择。分享屏幕或输入敏感信息前请关闭显示。
- 为早期 Windows 10 增加 DPI 兼容处理，修复部分异常配置导致的启动失败。完整压缩包新增离线启动检查。
- Settings now group advanced controls and keep the preview visible while scrolling. Improved pointer and keycap continuity across Windows menus, scaling tools and display changes.
- Keyboard effects remain opt-in. Key labels default to on and remember your choice. Turn them off before typing sensitive information or sharing your screen.
- Added a fallback for older Windows DPI APIs, handling for malformed settings and an offline startup check.

## 7.3.7

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.7)

- 14 种指针可独立设置大小。新增滚轮拉扯、弹出键帽和飞散字符，真实按键显示只在本次运行生效。
- 新增默认关闭的键盘和鼠标统计，支持热力图、排行、五键和滚轮计数、屏幕与桌面移动距离。有线 G502 HERO 支持自动读取 DPI。
- 改进高权限窗口和输入法显示，支持按应用避让，并减少形态过渡、统计页刷新与高频输入开销。
- Added per-shape sizing, scroll feedback, keycaps, scattered symbols, optional local keyboard and mouse statistics, and DPI-based travel estimates.
- Improved elevated-window and IME handling, added app exclusions and experimental Winlator support, and reduced rendering and statistics overhead.

## 7.3.6

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.6)

- Install 15 static Windows cursors for the current account. Preserve the original scheme across updates and recover interrupted changes.
- Draw 14 standard pointer shapes through UIAccess, improve transitions to and from the native fallback, and reuse settled frames during holds and drags.
- Limit repeated update checks and schedule automatic retries after GitHub rate limits.

### 系统指针主题与菜单切换

- 新增「系统指针主题」，可安装、更新和还原 15 个静态指针。保留首次安装前的方案，操作中断时尝试回滚。
- UIAccess 支持 14 种标准指针，调整进入和离开系统界面时的显示顺序，减少闪烁、重影和重复绘制。
- 减少重复的更新请求，遇到 GitHub 限流时提示重试时间。

## 7.3.5

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.5)

- Improve Shell and UIAccess pacing, reduce conversion overhead and coalesce short fallback transitions to reduce flicker.
- Keep AppStarting's themed rotating line, use physical cursor coordinates across mixed-DPI monitors, and switch Excel's top-border resize pointer immediately.
- Add a Show tray icon setting and preserve it across preset changes and theme imports.

### 系统界面、跨屏与托盘

- 优化开始菜单、任务栏、Alt+Tab 和 Win+G 的动效节奏，减少备用指针闪烁与资源占用。
- 修复后台忙碌指针静止开口圆环、混合 DPI 跨屏跳变和 Excel 顶部边框缩放指针延迟。
- 新增「显示托盘图标」开关，隐藏后仍可重新运行程序打开设置。

## 7.3.4

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.4)

- Edit the outline separately, invert or swap colors, and choose either monochrome contrast direction.
- Keep motion and shake-to-find on supported Shell arrows and links. Improve switcher, taskbar popup and Game Bar detection. UIAccess is optional and off by default.
- Show embedded release highlights after a successful in-app upgrade and on demand in Settings.

### 配色、系统界面与更新说明

- 新增独立描边、RGB 反色、内外互换和两种黑白配色，保留按键动效色。
- 改进任务切换、任务栏右键菜单和游戏栏的指针显示。系统菜单支持箭头与链接动效、摇晃放大和可选的 UIAccess 辅助显示。
- 手动或自动热切换成功后弹出本版更新，系统设置可离线重看。

## 7.3.3

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.3)

- Fixed the pointer disappearing over Microsoft Pinyin candidates. A static, theme-matched pointer appears over the list and animation resumes on exit or dismissal.
- Skip cloaked windows when looking underneath the overlay. The tray and Settings now use the same name for the system pointer fallback option.

### 微软输入法候选框

- 修复鼠标移入微软拼音候选框时指针被遮挡的问题。候选框内显示同主题的静态指针，移出或收起候选框后恢复动画。
- 查找覆盖层下方的窗口时跳过已隐藏的输入面板。托盘和设置页的开关统一为「系统界面使用备用指针」。

## 7.3.2

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.2)

- Shake the mouse back and forth to find the pointer. Speed controls its size up to 7×. Choose from three levels of elastic stretch and preview them in Settings.
- Sustained shakes produce optional stars. Clicking or pressing a key stops the effect and eases the pointer back to normal size in about 150 ms.

### 寻找指针

- 快速来回晃动鼠标，指针随速度线性放大。上限可设为 2～7 倍，默认 7 倍。提供轻弹、Q 弹、超弹三档和两种速度的预览。
- 连续晃动约 1.2 秒后冒出小星星，可单独关闭。停手后指针自然回弹，点击或按键后约 150 毫秒内平滑收回。
- 单向移动、画一圈、拖动或全屏时不会触发。四款指针共用设置。

## 7.3.1

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.1)

- Check and install stable releases from Settings or the tray. Optional automatic updates preserve the current pointer and pause state, with rollback on startup failure.
- Choose one of three follow profiles. Older speeds map to the closest profile.
- Keep a static themed pointer while switching tasks or pausing animation. A recovery process attempts to restore the original Windows pointers after a crash.

### 应用内更新

- 在「系统设置」和托盘菜单中检查 GitHub 正式发布版。比较版本号后可一键下载、校验并切换，也可开启自动更新。
- 新进程准备好后再交接静态指针、配置和暂停状态。启动失败时尝试恢复旧程序。保留 `MorphCursor.previous.bak` 以备手动恢复。

### 跟随手感与指针恢复

- 跟随手感提供柔和、均衡、灵敏三档，分别使用 18、24、28。旧配置和主题自动匹配到最近的档位。
- 暂停动画、全屏避让与 Alt+Tab 使用静态主题指针。恢复动画时从当前鼠标位置开始。
- 新增独立恢复进程。主程序异常结束后尝试立即还原原始指针方案，保留下次启动恢复机制。

## 7.3.0

[Release notes / 发布说明](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.0)

### 六轮迭代，一次正式发布

以下六轮本地试用都基于 7.2.4，合并为 7.3.0 发布。前几轮尝试过的动作在后续迭代中有调整。

1. **暖白界面**。重绘设置窗口和应用图标，换用低饱和配色。左侧可实时试按，右侧可切换预设、调整主色和按键动效色。
2. **回弹测试**。中键按下时整体收紧并变色，松开后往复回弹，振幅逐渐衰减。新增「回弹势能」滑块，范围为 0–4×，默认 1×。设为 0 仍会平滑复位。
3. **形变回弹**。每种动作沿自己的形变方向回弹。V 形指针只回弹被压下的那一臂，圆点缩小后向外弹、放大后向内弹。按压越深，回弹越明显。不同动作可以分别松开。
4. **双向偏转**。切角箭头和 Windows 经典都试过以箭尖为轴、左右各偏转 6° 的方案。切角箭头保留了这个方向感，经典箭头的左键动作在下一轮改为合拢两翼。
5. **切角和两翼**。切角箭头分别收拢左角和右角，内凹处随之移动。Windows 经典默认左键让两翼轻微合拢，箭尖和箭杆固定，右键仍顺时针偏转。中键默认整体收缩。
6. **自定义按键动效**。每套指针各有三种动作，左、中、右键可以重复选择或单独关闭。多个键共用同一动作时，最后一个键松开才回弹。设置和导出的主题会记住分配与势能。「恢复默认动效」只重置当前指针的三个按键。

### Six iterations in one release

These changes were tested locally on top of 7.2.4 and ship together in 7.3.0.

1. **Settings redesign.** Introduced a warm, low-saturation palette, a new app icon and a live preview. You can set the base and button colors separately.
2. **Release spring.** Added a middle-button squeeze with a color change. The spring settles over several swings. Energy ranges from 0 to 4× and defaults to 1×. Zero returns smoothly without overshooting.
3. **Shape-specific rebound.** Each motion follows its own path back. A pressed chevron arm springs back on its own, and a dot rebounds in the opposite direction to its size change. Deeper presses store more energy.
4. **Opposing tilts.** We tested ±6° rotations around the tip for both arrows. Cut Arrow kept the opposing tilts. The next iteration changed the default left press on Windows Classic.
5. **Corners and wings.** Cut Arrow draws in the selected corner and moves the notch with it. Windows Classic gently folds both wings toward a fixed stem on a left press and still tilts clockwise on a right press.
6. **Button assignments.** Choose any of the preset's three motions or turn feedback off for each button. Different motions release independently. A shared motion waits for the last button to lift. Profiles and exported themes retain the assignments and energy. Resetting the assignments leaves the rest of the preset intact.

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

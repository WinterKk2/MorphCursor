<h1 align="center">MorphCursor</h1>

<p align="center">
  Four animated pointers for Windows. Pick a motion for each mouse button and tune how the pointer springs back.
</p>

<p align="center">
  <a href="https://github.com/WinterKk2/MorphCursor/releases/latest"><strong>Download for Windows x64</strong></a>
  &nbsp;·&nbsp; <a href="CHANGELOG.md">What's new</a>
  &nbsp;·&nbsp; <a href="README.zh-CN.md" lang="zh-CN">简体中文</a>
</p>

**[v7.3.9](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.9)** adds a full English / Chinese UI switch, charged & bouncing keyboard effects with sparkling debris, screenshot capture exclusion, and shake-to-find hold duration. [Update in place](#update-in-place) from 7.3.1 or later.

![MorphCursor 7.3.0 compares Chevron, Cut Arrow, Soft Dot and Windows Classic during left, middle and right clicks, text selection, link clicks and resizing](assets/morphcursor-presets.gif)

**Four presets, same input.** Watch the left click first. Chevron shortens one arm, Cut Arrow folds a corner, Soft Dot shrinks, and Windows Classic folds both wings.

*The GIF uses the app’s renderer, simulated input and default button assignments. The pointers are enlarged and the motion slowed down. The link example shows both the hand and ring styles.*

## Get started

**Windows 10 or 11, x64.** The release includes the .NET runtime.

**Upscaling**
MorphCursor yields to the Windows cursor while a detected Lossless Scaling or Magpie output covers the pointer. If another scaler shows two pointers, enter the player executable (for example `mpv.exe`) in **System Settings → App exclusions and compatibility** to yield whenever that player has focus.

**Winlator, Wine, VMs and remote desktops (experimental)**
If animation stops in a fullscreen container or the pointer flickers, try the optional Winlator compatibility mode in System Settings. It uses virtual desktop coordinates and caps desktop and helper rendering at 60 FPS and native fallback at 30 FPS, and suspends ordinary fullscreen pausing. Detected League of Legends matches and application-drawn cursors still take priority. Turning the mode off restores your preferences. Android devices have not been tested. Host-side cursor composition and coordinate mapping can still cause issues. Please include your Winlator and Wine versions, container resolution, scaling and steps in [#6](https://github.com/WinterKk2/MorphCursor/issues/6).

1. Download the ZIP ending in `-windows-x64.zip` from the [latest release](https://github.com/WinterKk2/MorphCursor/releases/latest) and extract the entire archive.
2. Run `MorphCursor.exe` from the extracted folder to try it. For a Start menu shortcut, run `Install.cmd` instead, then launch MorphCursor from Start.
3. Pick a preset in Settings and try the controls below the live preview. Drag across the sample text, then hover over the link and move away halfway through the transition.

**Press `Ctrl+Alt+M` to pause animation and keep a static themed pointer.** Press it again to resume. Closing Settings keeps MorphCursor running. Double-click the tray icon to reopen Settings or right-click it and choose **Exit** to quit and restore your previous Windows pointers. You can hide the tray icon in Settings and run MorphCursor.exe again to reopen Settings.

## Input effects and statistics

Set sizes for individual pointer shapes in **Appearance**. Under **Effects**, try wheel stretch, pop-up keycaps or scattered glyphs. Choose between **Charge** (hold for higher keycap jumps or high-speed bouncing glyphs with sparkling debris) and **Auto-repeat** (2–24 /s). Keyboard effects are off by default. Once enabled, they show key names by default. Turning **Show actual keys** off gives blank caps or random symbols and persists across restarts. Turn it off before entering sensitive text or sharing your screen. Some password fields cannot be detected.

In **Statistics**, keyboard and mouse counters are separately opt-in. See today's totals or lifetime counts, key rankings, five mouse buttons, wheel directions and distance. Screen travel uses sampled pixel positions. Desk travel uses relative motion and the DPI at the time. Moving a wired Logitech G502 HERO triggers periodic DPI checks. For other mice, enter the sensor DPI manually. Intervals without a known DPI only contribute to screen distance.

Statistics stay in `%LOCALAPPDATA%\MorphCursor\key-statistics.json` for standard installations. The file stores aggregate counts, travel, date and settings. It contains no input text, key sequence, click locations or movement history. Turning off a counter preserves previous totals. Clear each device on its statistics page.

## Find the pointer

Shake the mouse quickly from side to side or up and down. Faster movement makes the pointer larger. Keep shaking for about 1.2 seconds to see dizzy stars that linger briefly after you stop. Configure how long the enlarged size stays (0.3–5 s or until you move the mouse again) with a smooth spring return, or click or press a key to return immediately. Clicks still land immediately.

Under **Find the pointer**, compare the gentle and fast previews. Choose a maximum size from 2× to 7× (default 7×) and one of three elasticity levels. You can turn off the stars separately or disable the entire feature. All four presets share these settings.

A straight sweep, a single circle, dragging and fullscreen use do not trigger the effect.

## Pointer colors

Set the fill under **Appearance** and expand **Colors and outline** for outline and click colors. Invert the RGB channels while keeping alpha, swap the fill and outline, or select black with a white outline or the reverse. Switch to **Original** to restore the custom palette for that preset.

## Update in place

After a successful automatic or manual in-app update, a non-blocking window shows the release highlights. Fullscreen use delays the popup. Open **System → What's new** to read them again offline.

Select **检查更新** in System Settings or under **更多选项** in the tray menu and choose **立即更新** when a new stable version is available. Automatic installation is opt-in. When enabled, checks run about 15 seconds after launch and every 24 hours while running.

MorphCursor checks the [latest stable release](https://github.com/WinterKk2/MorphCursor/releases/latest), validates the archive size, GitHub SHA-256 digest and executable version, then replaces only `MorphCursor.exe` in the current writable folder. The previous version maintains a static cursor while the new process takes over. A failed startup triggers a rollback attempt. A successful update leaves `MorphCursor.previous.bak` for recovery. The `MorphCursor.preview` marker keeps trial settings separate after an upgrade.

## Assign button animations

Pick a preset in **指针外观**, then open **键鼠动效 → 点击动效**. Give each button one of the preset’s three animations, reuse a favorite, or choose **无动效** (off). The mouse buttons keep their normal functions.

To try the **custom Cut Arrow setup** below, swap the middle and right animations from the GIF. The middle button now folds the right corner, and the right button squeezes the whole pointer.

![Cut Arrow with a separate animation for the left, middle and right mouse buttons](assets/button-animations.png)

Hold a button over the preview and release it to see the rebound. When two buttons share a motion, it rebounds as you release the last one. Use **恢复默认动效** to reset only the current preset’s button assignments.

## Tune the pointer

The settings window, tray menu, statistics, and release notes support both Simplified Chinese and English via the header language switcher. Changes take effect immediately and save automatically.

| Setting | What to try |
| --- | --- |
| Preset · 预设外观 | Choose Chevron, Cut Arrow, Soft Dot, or Windows Classic. Each remembers its own size, colors, stroke, link style, and motion. |
| Colors · 配色与描边 | Set the base color (**主色**) and button effect color (**按键动效色**) separately. |
| Rebound · 运动手感 → 松开回弹 | Try the same press at 0, 1× and 4×. Zero disables the bounce. At equal press depth, 4× energy gives about twice the default amplitude. |
| Link style · 链接指针样式 | Choose a ring (**极简圆环**) or a hand (**灵动手型**) with any preset. You can also switch from the tray. |
| Inertia · 移动拉伸 | Try `0×` for no stretch, then increase it up to `5×`. The pointer body bends opposite the direction of travel. Windows still determines where clicks land. |
| Motion · 运动手感 | Choose Soft, Balanced or Responsive under 跟随手感. Each preset remembers its own choice. Expand **刷新与性能** to set the refresh cap between 30 and 240 Hz. |
| Reset and share | **恢复预设** resets only the active preset. Use **导出主题** to export a JSON theme and **导入主题** to import one. |

## When the pointer changes back

- **Windows menus.** Start, taskbar context menus, Search, Alt+Tab, Microsoft Pinyin candidates and supported Game Bar surfaces use themed fallback cursors. Arrows and links support animation and shake-to-find. Disable **备用指针保留弹性和按键动效** to keep the fallback static.
- **Optional UIAccess display helper.** Off by default. The standard fallback works without it. Local installation requires explicit administrator approval and adds a self-signed code-signing certificate to the machine's Trusted Root store for all users. Automatic updates never install the helper or certificate. [Installation and removal guide (Chinese)](https://github.com/WinterKk2/MorphCursor/blob/main/docs/UIAccess.zh-CN.md).
- **Windows cursor theme.** In **系统设置 → 系统指针主题**, select **安装当前主题** to install 15 static cursors for your account. The theme stays active after exit. Selecting **更新当前主题** preserves the original backup. Use **还原 Windows 指针** to restore the scheme you had before the first installation. Spring motion, clicks, and shake-to-find still require MorphCursor.
- **Brushes, zoom tools, and custom cursors.** MorphCursor hides its overlay when it detects an unfamiliar cursor so you can see the tool the app provides.
- **Fullscreen games and video.** Automatic fullscreen pause is on by default. MorphCursor draws a click-through overlay outside other processes. If a game or protected app has trouble with overlays, pause MorphCursor with `Ctrl+Alt+M`.

Fullscreen pause, manual pause and oversized fallback images use a static version of your theme. Games that draw their own cursors may still show those cursors. Disable 隐藏 Windows 原生指针 to retain native pointers.

A recovery process removes temporary overrides after a crash. It preserves installed themes and rolls back interrupted theme changes. If both processes stop together or power is lost, launch MorphCursor again and quit from the tray to restore the original scheme.

If the pointer disappears, pause MorphCursor first. If the shortcut is unavailable, use the tray menu to pause or quit. For a [bug report](https://github.com/WinterKk2/MorphCursor/issues/new?template=bug_report.yml), include the Windows version, display scaling, active preset, and steps to reproduce.

## Installation and configuration

<details>
<summary>Verify a download, update, or uninstall</summary>

Open PowerShell in your download folder. Compare the hash for your ZIP with the value in the matching `.zip.sha256` file on the release page.

```powershell
Get-FileHash .\MorphCursor-*-windows-x64.zip -Algorithm SHA256
```

For a manual update from 7.3.0 or earlier, exit the old version from the tray. Extract the new ZIP into a fresh folder. If you installed MorphCursor, run the new `Install.cmd`. It installs for the current Windows user.

The installed Windows cursor theme and its backup survive uninstallation. To remove that theme, select **还原 Windows 指针** before uninstalling. If you installed the local UIAccess helper, use **系统设置 → 开始菜单与任务栏 → 卸载组件和证书** first. To uninstall, quit MorphCursor, then use Windows **Installed apps** or run `Uninstall.cmd`. Both keep personal settings and presets by default.

</details>

<details>
<summary>Settings files, themes, and startup</summary>

Both portable and installed copies read the same files under `%LOCALAPPDATA%\MorphCursor\`.

| File | Contents |
| --- | --- |
| `settings.json` | Active settings. On first launch, MorphCursor reads the [bundled defaults](https://github.com/WinterKk2/MorphCursor/blob/main/src/MorphCursor.App/settings.json). |
| `preset-profiles.json` | Edits saved separately for each preset. |

`hideNativeCursor` and `shellCursorFallback` control native pointer hiding and the themed system fallback. Both default to `true`. Fullscreen pause, click snapping, startup, and diagnostics also apply across presets.

Exported themes use a versioned JSON wrapper. This example selects the hand cursor for links.

```json
{
  "schemaVersion": 1,
  "name": "Chevron with hand",
  "settings": {
    "preset": "VibeMinimal",
    "baseStyle": "Chevron",
    "linkStyle": "Hand"
  }
}
```

`linkStyle` accepts `Circle` or `Hand`. The legacy preset ID `NeonTrail` means Cut Arrow. Older trail settings are ignored.

Themes also store `leftButtonAnimation`, `middleButtonAnimation`, `rightButtonAnimation`, and `releaseBounceEnergy`. Older themes default to `Primary`, `Squeeze`, `Secondary`, and `1` respectively. Set a button to `None` to disable its animation.

Enable **登录 Windows 后自动启动** to start in the tray at sign-in. If you move a portable copy, open it again from the new location to refresh the startup entry. You can also launch it with `MorphCursor.exe --start-minimized`.

</details>

## Build from source

On Windows with the .NET 8 SDK, run these commands from the repository root.

```powershell
dotnet build MorphCursor.sln -c Release
dotnet run --project tests/MorphCursor.SmokeTests/MorphCursor.SmokeTests.csproj -c Release --no-build
dotnet run --project src/MorphCursor.App/MorphCursor.App.csproj -c Release --no-build
```

[Architecture](https://github.com/WinterKk2/MorphCursor/blob/main/docs/ARCHITECTURE.md) · [Contributing](https://github.com/WinterKk2/MorphCursor/blob/main/CONTRIBUTING.md) · [Support](SUPPORT.md) · [Security](SECURITY.md) · [MIT license](LICENSE)

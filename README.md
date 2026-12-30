<h1 align="center">MorphCursor</h1>

<p align="center">
  A free, open-source cursor for Windows 10 and 11.<br>
  It bends when you click, springs back when you let go, and grows when you shake the mouse.
</p>

<p align="center">
  <a href="https://github.com/WinterKk2/MorphCursor/releases/latest"><strong>Download for Windows x64</strong></a>
  &nbsp;·&nbsp; <a href="#install-with-scoop">Install with Scoop</a>
  &nbsp;·&nbsp; <a href="CHANGELOG.md">What's new</a>
  &nbsp;·&nbsp; <a href="README.zh-CN.md" lang="zh-CN">简体中文</a>
</p>

<p align="center">
  <img src="assets/four-styles.gif" width="376" alt="Chevron, Cut Arrow, Soft Dot and Windows Classic responding to the same left, right and middle clicks">
  <img src="assets/shake-to-find.gif" width="376" alt="A purple arrow grows as the mouse shakes, sparkles and springs back to normal size">
</p>

[Get started](#get-started) · [Updates](#update-in-place) · [Troubleshooting](#troubleshooting) · [Uninstall](#uninstall)

**Watch the left click.** Chevron shortens one arm, Cut Arrow tucks in a corner, Soft Dot shrinks, and Windows Classic folds both wings. Windows still decides where the click lands.

*The demos use simulated input, enlarged pointers and slower clicks. [Compare text selection, links and resizing](assets/morphcursor-presets.gif).*

## Get started

1. Open the [latest release](https://github.com/WinterKk2/MorphCursor/releases/latest). Under **Assets**, download the file ending in `-windows-x64.zip` and extract the entire ZIP. The .NET runtime is included.
2. Open the extracted **MorphCursor** folder. Run `MorphCursor.exe` to try it without installing. To install it for your Windows account, run `Install.cmd` instead, then launch MorphCursor from Start.
3. **Select EN in the upper-right corner** if Settings opens in Chinese. The tray menu, stats and in-app release notes switch to English too. MorphCursor remembers your choice.
4. Pick a preset under **Appearance**. In **Live preview**, hold **Left** and let go. Then hover over **Link** and move away mid-transition to see the pointer change shape.

| Action | How |
| --- | --- |
| Pause or resume | Press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>M</kbd>. Pausing keeps a static version of your theme. |
| Reopen Settings | Double-click the tray icon. If you hid it, run `MorphCursor.exe` again and turn on **System → Show tray icon**. |
| Quit completely | Right-click the tray icon and choose **Exit**. Closing Settings leaves MorphCursor running. |
| Start at sign-in | Turn on **System → Start with Windows**. If you move a portable copy, launch it once from its new folder. |

### Install with Scoop

If you already use [Scoop](https://scoop.sh/), add the [MorphCursor bucket](https://github.com/WinterKk2/scoop-morphcursor) once, then install the app.

```powershell
scoop bucket add morphcursor https://github.com/WinterKk2/scoop-morphcursor
scoop install morphcursor
```

Launch it from the Scoop shortcut. Leave **Auto-update stable releases** off and quit MorphCursor before running `scoop update morphcursor` or `scoop uninstall morphcursor`. Skip `Install.cmd` and `Uninstall.cmd` for this copy.

Prefer WinGet? [Track the submission to Microsoft's package repository](https://github.com/microsoft/winget-pkgs/pull/520695).

## Make it yours

Each preset remembers its own appearance, motion and click animations. Changes save automatically. Use **Reset preset** to start over with just the selected preset.

| Try this | Where to find it |
| --- | --- |
| Make the text cursor larger without changing the arrow | **Appearance → Size by shape**. Select **Text** and move the slider. **Use default** removes that override. |
| Make the pointer easier to see | **Appearance → Colors & outline**. Adjust the outline and click color separately. Try **Invert**, **Swap**, **Dark** or **Light**. **Original** brings back your custom palette. |
| Switch between a ring and a hand over links | **Appearance → Link cursor**. Choose **Minimal ring** or **Animated hand**. |
| Reduce the wobble | **Motion → Follow feel**. Try **Responsive**, then reduce **Motion stretch** or **Release bounce**. Set either to zero to disable that effect. |
| Limit frame rate | **Motion → Refresh & performance**. Choose a cap from 30 to 240 Hz. **Low-power mode** limits rendering to 60 Hz. |
| Give each button a different reaction | **Effects → Click animations**. Choose an animation for each button or **None** to leave one still. **Reset effects** restores just these assignments. |

For example, select **Cut Arrow** and assign **Tuck left** to the left button, **Tuck right** to the middle button and **Squeeze** to the right button. This changes only the animation. If two buttons share an animation, the pointer rebounds when you release the last one.

### Find the pointer

Shake the mouse quickly from side to side or up and down. The faster you shake, the larger the pointer gets. Keep going for about 1.2 seconds to see stars. The gesture ignores straight sweeps, single circles and drags.

In **Finder**, compare **Light shake** and **Fast shake**, then adjust **Max zoom** (2× to 7×, default 7×), **Elasticity** and **Hold time**. Choose **Move** to keep the pointer enlarged until you move it again, or pick a delay from 0.3 to 5 seconds. A click or keypress ends the hold early. Turn off **Sparkles on sustained shake** to keep the zoom alone.

### Wheel and keyboard effects

In **Effects**, try **Wheel stretch** to pull the pointer in the direction you scroll. Enable **Keyboard effects** to try **Keycaps** or **Scattered glyphs**.

- **Hold to charge** makes a keycap jump higher or sends a single glyph farther the longer you hold a key.
- **Auto-repeat** produces 2 to 24 effects per second while the key is down.

> **Keyboard effects are off by default.** When you enable them, **Show actual keys** starts on. Turn it off before sharing your screen or typing sensitive information. Some password fields cannot be detected. With labels off, you get blank keycaps or random symbols. This choice persists across restarts.

<details>
<summary>See the Effects tab in English</summary>

![English Effects tab with the live preview, wheel stretch, keycap size, Show actual keys and hold modes](assets/effects.en.png)

</details>

### Local statistics

In **Stats**, keyboard and mouse counters are opt-in and independent. You can see daily and lifetime totals, key rankings, clicks across five buttons, wheel directions and distance. Turn off keyboard stats before entering sensitive information.

- **Screen distance** uses sampled cursor positions. **Desk distance** estimates physical travel from relative mouse movement and the sensor DPI. MorphCursor checks the wired Logitech G502 HERO automatically. For other mice, enter the DPI manually. Without a known DPI, only screen distance increases.
- MorphCursor stores aggregate counts, distance, dates and preferences locally in `%LOCALAPPDATA%\MorphCursor\key-statistics.json`. It does not save typed text, key order, click locations or movement paths. Disabling a counter keeps its totals. Use **Clear keyboard stats** or **Clear mouse stats** to reset one set of totals.

<details>
<summary>Settings files, startup options and JSON themes</summary>

Standard portable and installed copies share `%LOCALAPPDATA%\MorphCursor\`. The main files are `settings.json` (active settings), `preset-profiles.json` (per-preset edits) and `key-statistics.json` (optional stats). MorphCursor reads the [bundled defaults](https://github.com/WinterKk2/MorphCursor/blob/main/src/MorphCursor.App/settings.json) on first launch.

`hideNativeCursor` and `shellCursorFallback` are both on by default. They control Windows cursor hiding and the themed fallback on system UI. Run `MorphCursor.exe --start-minimized` to start in the tray.

Use **Export theme** and **Import theme** to share a preset. This example uses a hand over links.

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

`linkStyle` accepts `Circle` or `Hand`. The legacy ID `NeonTrail` selects Cut Arrow. Older trail settings are ignored. The defaults for `leftButtonAnimation`, `middleButtonAnimation`, `rightButtonAnimation` and `releaseBounceEnergy` are `Primary`, `Squeeze`, `Secondary` and `1`. Set a button to `None` to disable its animation.

</details>

## Update in place

For portable and installed copies running **7.3.1 or later**, choose **System → Check updates** or **More options → Check for updates…** in the tray menu. Select **Update now** when a stable release is available. **Auto-update stable releases** is opt-in. When enabled, it checks about 15 seconds after launch and every 24 hours while running.

**System → What's new** reopens release highlights offline. The update popup waits until you leave fullscreen. For Scoop, use the [Scoop commands](#install-with-scoop).

If you installed a static cursor theme before [v7.3.9](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.9), select **System → System cursor theme → Update theme** once to refresh the **Busy** and **Working** cursors.

<details>
<summary>Verify the ZIP, update manually or check how rollback works</summary>

Run this command in your download folder and compare the hash with the matching `.zip.sha256` file on the [release page](https://github.com/WinterKk2/MorphCursor/releases/latest).

```powershell
Get-FileHash .\MorphCursor-*-windows-x64.zip -Algorithm SHA256
```

For a manual update, including from 7.3.0 or earlier, choose **Exit** from the tray and extract the new ZIP into a fresh folder. Run the new `MorphCursor.exe` for a portable copy or `Install.cmd` for an installed copy.

The in-app updater checks the archive size, GitHub SHA-256 digest and executable version. It replaces only `MorphCursor.exe` in the current writable folder. The old process keeps a static pointer visible while the new one starts. If startup fails, the updater attempts to roll back. A successful update keeps `MorphCursor.previous.bak`. The `MorphCursor.preview` marker keeps trial settings separate.

</details>

## Troubleshooting

**Missing pointer?** Press `Ctrl+Alt+M` to pause, or use the tray menu to pause or exit. A recovery process removes temporary overrides after a crash. If both processes stop together or power is lost, launch MorphCursor again and choose **Exit**. If you installed a [static theme](#keep-the-theme-after-exit), it stays in place.

**App won't open?** Run `StartupCheck.cmd` from the fully extracted ZIP. It checks display scaling, settings and offline rendering without changing your cursors. See [Support](SUPPORT.md) or [report a bug](https://github.com/WinterKk2/MorphCursor/issues/new?template=bug_report.yml) with the result code, app and Windows versions, display scaling, preset and steps to reproduce.

**Cursor missing from a recording?** Turn off **System → Hide cursor in screenshots & recordings** to include the animation. This option is on by default and works with supported capture tools on Windows 10 version 2004 or later. Check a short recording before sharing it.

<details>
<summary>Start, taskbar, Alt+Tab, Task View and input methods</summary>

Open **System → Start menu & taskbar**. **Use fallback cursor on system UI** supplies a themed cursor on supported Windows menus, Game Bar and input method panels. Turn off **Animate fallback cursor** for a static version. Shake-to-find works on fallback arrows and links within Windows' cursor size limits. Task View (Win+Tab) favors the system cursor.

**Use UIAccess overlay** can keep animations visible over more system windows. It's off by default. Installing the helper requires administrator approval and adds a self-signed code-signing certificate to the machine's Trusted Root store for all users. App updates never install it automatically. Turning the switch off leaves the component installed. **Uninstall helper & cert** removes it and its certificate. [UIAccess guide in Chinese](https://github.com/WinterKk2/MorphCursor/blob/main/docs/UIAccess.zh-CN.md)

</details>

<details>
<summary>Fullscreen games, custom cursors and scaling tools</summary>

MorphCursor pauses animation in fullscreen games and video by default. It draws a click-through overlay outside the target process. Apps with their own brushes, zoom tools or game cursors can still show those cursors. If you prefer the native pointer, turn off **System → Start menu & taskbar → Hide native Windows cursor**.

MorphCursor also steps aside over detected Lossless Scaling and Magpie output. If you see two pointers in another app, add its executable name (for example, `mpv.exe`) under **System → Exclusions & compatibility → App exclusions**.

</details>

<details>
<summary>Winlator, Wine, virtual machines and remote desktops</summary>

If the pointer flickers or stops animating in a fullscreen container, try **System → Exclusions & compatibility → Winlator compatibility · Experimental**. This experimental option uses virtual desktop coordinates, caps desktop and helper rendering at 60 FPS and fallback animation at 30 FPS, and suspends ordinary fullscreen pausing. Detected League of Legends matches and app-drawn cursors still take priority.

Android devices have not been tested. To help diagnose a Winlator problem, include your Winlator and Wine versions, container resolution, scaling and reproduction steps in [issue #6](https://github.com/WinterKk2/MorphCursor/issues/6).

</details>

## Keep the theme after exit

Choose **System → System cursor theme → Install theme** to save 15 static cursors for your Windows account. They stay active after you quit or uninstall MorphCursor. Animation still requires the app to run.

After editing your colors or sizes, use **Update theme** to refresh the cursors while keeping the original backup. **Restore defaults** brings back the Windows scheme you used before the first installation.

## Uninstall

If you installed a static theme and want your old cursors back, use **Restore defaults** first. If you installed UIAccess, select **System → Start menu & taskbar → Uninstall helper & cert**. Then follow the steps for your copy.

| How you installed it | How to remove it |
| --- | --- |
| Portable ZIP | Turn off **Start with Windows** if enabled, exit from the tray and delete the extracted folder. |
| `Install.cmd` | Exit from the tray, then uninstall MorphCursor in Windows **Settings → Apps** or run `Uninstall.cmd`. The uninstaller removes the startup entry and keeps personal settings by default. |
| Scoop | Turn off **Start with Windows** if enabled, exit from the tray and run `scoop uninstall morphcursor`. |

## Build from source

On Windows with the .NET 8 SDK, run these commands from the repository root.

```powershell
dotnet build MorphCursor.sln -c Release
dotnet run --project tests/MorphCursor.SmokeTests/MorphCursor.SmokeTests.csproj -c Release --no-build
dotnet run --project src/MorphCursor.App/MorphCursor.App.csproj -c Release --no-build
```

[Architecture](https://github.com/WinterKk2/MorphCursor/blob/main/docs/ARCHITECTURE.md) · [Contributing](https://github.com/WinterKk2/MorphCursor/blob/main/CONTRIBUTING.md) · [Support](SUPPORT.md) · [Security](SECURITY.md) · [MIT license](LICENSE)

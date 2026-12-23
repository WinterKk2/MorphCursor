## MorphCursor 7.3.1 · Windows x64

**Check for updates from System Settings or the tray.** Choose **检查更新**, then **立即更新** to download the latest stable release. Automatic installation is optional and off by default. During the switch the pointer briefly stays static. The new process takes over your settings and pause state. If startup fails, MorphCursor attempts to restore the previous version.

- Choose **柔和** (Soft), **均衡** (Balanced) or **灵敏** (Responsive) under **运动手感 → 跟随手感**. Each preset remembers its choice. Older themes map to the nearest supported speed.
- Alt+Tab, fullscreen pause and manual pause now use a static version of the selected theme by default. Press `Ctrl+Alt+M` to pause or resume animation. Quit from the tray to restore your Windows pointers.
- A recovery process waits for the main process and attempts to restore the original pointers if it stops unexpectedly.

**Upgrading from 7.3.0 or earlier** — Exit from the tray, extract `MorphCursor-7.3.1-windows-x64.zip` into a new folder and run `MorphCursor.exe`. For a per-user installation, run `Install.cmd`. In-app updates are available from 7.3.1 onward.

**Unsigned build.** Compare the ZIP’s SHA-256 hash with the attached `.sha256` file.

## 中文更新说明

**可以直接在软件里更新了。** 打开「系统设置」或右键托盘图标，选择「检查更新」。发现新版后点「立即更新」，程序会下载并校验安装包。交接期间指针会短暂保持静态，新版接手后保留原来的预设和暂停状态。新版启动失败时，程序会尝试回滚。

- **自动更新默认关闭。** 开启「自动检查并安装正式版」后，程序会在开启或启动约 15 秒后检查，持续运行期间每隔 24 小时再检查一次。
- **跟随手感改为三档。** 「运动手感」里可以选柔和、均衡或灵敏，跟随速度分别为 18、24、28。每套外观单独记忆，旧配置与导入主题按原速度就近匹配。
- **系统界面保留主题。** 默认设置下，Alt+Tab、全屏避让和手动暂停都使用当前主题的静态指针。按 `Ctrl+Alt+M` 暂停或继续动画，从托盘退出可恢复原始 Windows 指针。
- **异常退出恢复。** 主程序意外结束时，独立的恢复进程会尝试还原原来的指针。若两个进程一起结束，下次启动会再次尝试恢复。

**从 7.3.0 或更早版本升级**，请先从托盘退出旧版，下载 `MorphCursor-7.3.1-windows-x64.zip` 并完整解压到新目录。双击 `MorphCursor.exe` 运行，或用 `Install.cmd` 安装到当前用户。已使用 7.3.1-preview.2 的用户可直接在软件内更新，试用目录继续使用独立配置。

**此版本未签名。** 可将下载文件的 SHA-256 与附件中的 `.sha256` 文件比对。

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.0...v7.3.1)

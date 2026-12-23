## MorphCursor 7.3.2 · Windows x64

**找不到指针时，快速来回晃两下鼠标。** 甩得越快，指针就越大。换向时像果冻一样拉伸、挤压，停手后弹回原来的大小。感谢提出这个点子的朋友！

- 在「寻找指针」里选择 2～7 倍的放大上限（默认 7 倍），试试轻弹、Q 弹和超弹三种手感。点「快甩预览」可看到倍率变化。
- 连续晃动约 1.2 秒，指针周围会冒出小星星。可以单独关闭星星，也可以关闭整个功能。
- 点击或按键后，指针会在约 150 毫秒内平滑收回，点击照常生效。单向移动、画一圈、拖动或全屏时不会触发放大。

**从视频里的 v7.3.0 升级**，还会获得 [v7.3.1](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.1) 的改进。跟随手感改为柔和、均衡、灵敏三档，避免极低跟随速度导致的飘移。Alt+Tab、暂停和全屏避让时默认保留当前主题的静态指针。主程序异常退出时，独立进程会尝试恢复原来的 Windows 指针。新增应用内更新，自动安装默认关闭。

### 安装与更新

- **v7.3.1 或 v7.3.2 试用版**，打开「系统设置」或右键托盘图标，选「检查更新」→「立即更新」。试用目录继续使用独立配置。
- **首次使用或 v7.3.0 及更早版本**，如有旧版在运行，先从托盘退出。下载 `MorphCursor-7.3.2-windows-x64.zip`，完整解压到新文件夹，双击 `MorphCursor.exe`。需要安装到当前用户时运行 `Install.cmd`。

可用附件中的 `.zip.sha256` 校验压缩包。

## English

**Shake the mouse to find your pointer.** Faster movement enlarges it up to 7×. The pointer stretches as you change direction and springs back when you stop. Keep shaking for about 1.2 seconds for optional stars. A click or key press brings it back smoothly in about 150 ms without delaying clicks.

Open **寻找指针** to preview two speeds, choose a size cap from 2× to 7×, change elasticity, or disable stars or the entire feature. Straight sweeps, a single circle, dragging and fullscreen use do not trigger the effect.

- **From 7.3.1 or a 7.3.2 preview**, choose **检查更新** and **立即更新** in Settings or the tray menu. Preview folders retain separate settings.
- **First install or 7.3.0 and earlier**, quit any running copy from the tray, extract the Windows x64 ZIP into a new folder, and run `MorphCursor.exe` or use `Install.cmd` for a per-user installation. Compare the ZIP with the attached SHA-256 checksum.

Upgrading from 7.3.0 also brings the in-app updater, three follow profiles, static themed pointers during task switching and pause, and recovery after an unexpected exit.

[Full diff / 本次源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.1...v7.3.2)

## MorphCursor 7.3.4 · Windows x64

### 本版更新

- **指针配色** 主色和描边可以单独调色，也能一键反色、交换内外或切换黑白。每套预设单独记忆，按键动效色保持不变。
- **系统界面动效** 开始菜单、任务栏和 Alt+Tab 支持箭头与链接动效。改进了任务栏右键菜单和 Win+G 的指针显示。
- **摇晃寻找指针** 从桌面晃进菜单时，指针可以继续放大、拉伸和冒星星。点击或按键后平滑缩回。
- **更新说明** 软件内更新成功后会弹出本版变化。以后也可以在「系统设置」里点「本版更新」重看。

### 使用与兼容性

默认使用动态备用指针。遇到闪烁或卡顿，可在「系统设置」中单独关闭「备用指针保留弹性和按键动效」。暂停、全屏避让或超大尺寸下仍会退回静态指针。Win10 LTSC 及部分 Game Bar 组合仍需要实机反馈。

**UIAccess 辅助显示默认关闭。** 仅在你主动安装并确认后，程序才会在 Program Files 安装辅助组件并向本机受信任根证书库添加一张自签名代码签名证书，影响所有用户。自动更新不会安装组件或证书。无需此功能时可直接使用备用指针。卸载前请先在设置中选择「卸载组件和证书」。[安装与移除说明](https://github.com/WinterKk2/MorphCursor/blob/v7.3.4/docs/UIAccess.zh-CN.md)

### 安装与更新

- v7.3.1 及以上版本可在托盘选择「检查更新」→「立即更新」。试用版在原目录内更新后仍使用独立的试用配置。
- 首次使用或从 v7.3.0 及更早版本升级，请先退出旧版，下载并完整解压 MorphCursor-7.3.4-windows-x64.zip。运行 MorphCursor.exe 或使用 Install.cmd 安装。

### English

Customize outlines, invert or swap colors, or use a black or white pointer with a contrasting outline. Keep shake-to-find and elastic motion across supported Windows menus and task switching. This release improves taskbar menu and Game Bar detection. In-app upgrades now show a summary after a successful handoff.

The optional UIAccess display helper is off by default. An explicit administrator-approved local installation adds a self-signed code-signing certificate to the machine's Trusted Root store for all users. Updates do not install it. Use the removal control in Settings before uninstalling the app. The built-in fallback works without the helper.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.3...v7.3.4)

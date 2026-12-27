## MorphCursor 7.3.6 · Windows x64

### 本版更新

- **系统指针主题** 在「系统设置」点击「安装当前主题」，即可把当前配色和大小保存为 15 个 Windows 静态指针。退出 MorphCursor 后仍能使用。
- **一键还原** 更换配色后可点击「更新当前主题」。无论更新多少次，「还原 Windows 指针」都会恢复首次安装前的方案。操作中断时，恢复进程会尝试回滚。
- **系统菜单** UIAccess 支持 14 种标准指针，包括文本、调整大小和后台忙碌。调整进入和离开开始菜单、任务栏和 Alt+Tab 时的显示顺序，减少静态指针闪现和重影。
- **长按与拖动** 按住按键且指针形状稳定后复用已有画面。关闭惯性拉扯后，拖动箭头时只需更新位置。
- **检查更新** 减少重复请求。遇到 GitHub 限流时会提示重试时间，开启自动更新后会安排重试。

### 使用与兼容性

静态主题仅在手动安装后生效，只影响当前 Windows 用户，无需管理员权限。弹性、按键动效和摇晃放大仍需运行 MorphCursor。卸载软件后静态主题仍会保留，想一并移除时请先点击「还原 Windows 指针」。

UIAccess 仍为可选功能，已有组件可继续使用。请同时开启「隐藏 Windows 原生指针」和「系统界面使用备用指针」。组件被遮挡或无法及时显示时，程序会自动使用备用指针。

### English

- **Keep your theme after exit.** Install 15 static Windows cursors for your account from System Settings. Updating the theme preserves your original scheme. Restore it before uninstalling if you want to remove the static cursors too.
- **Windows menus.** UIAccess now draws 14 standard pointer shapes. Changes to the display order reduce flicker and duplicate pointers when entering or leaving Start, the taskbar, and Alt+Tab. The native fallback remains available.
- **Performance and updates.** Reuse settled pointer images during holds and drags, reduce repeated update checks, and retry automatic checks after GitHub rate limits.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.5...v7.3.6)

## MorphCursor 7.3.3 · Windows x64

**修复了鼠标移到微软拼音候选词上时，指针被遮住或消失的问题。** 现在，指针进入候选框时会像在开始菜单里一样，显示为当前主题的静态样式。移开鼠标、选中候选词或按 Esc 收起候选框后，指针恢复动画。

此功能沿用「系统设置」里的「系统界面使用备用指针」开关，默认开启。托盘菜单里也能找到同名开关。

### 安装与更新

- 已在使用 v7.3.1、v7.3.2 或 v7.3.3 试用版的用户，右键托盘图标，选择「检查更新」→「立即更新」。从试用目录升级后继续使用独立配置。
- 首次使用或从 v7.3.0 及更早版本升级，请先退出正在运行的旧版，下载 `MorphCursor-7.3.3-windows-x64.zip` 并完整解压到新文件夹。双击 `MorphCursor.exe` 即可运行，也可用 `Install.cmd` 安装到当前用户。

## English

**Fixed the pointer disappearing over the Microsoft Pinyin candidate list.** Hovering over a candidate shows a static pointer in your current theme, just like the Start menu. Animation resumes when you move away, select a candidate or dismiss the list with Esc.

This uses the existing **系统界面使用备用指针** option, enabled by default. The tray menu and Settings now use the same label.

- **From 7.3.1, 7.3.2 or the 7.3.3 preview**, choose **检查更新** and **立即更新** from the tray. Preview folders retain their separate settings.
- **First install or 7.3.0 and earlier**, quit any running copy, extract the Windows x64 ZIP into a new folder and run `MorphCursor.exe`. Use `Install.cmd` for a per-user installation.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.2...v7.3.3)

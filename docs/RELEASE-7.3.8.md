## MorphCursor 7.3.8 · Windows x64

### 本版更新

- **按键显示提醒** 键盘动效默认关闭。如果你已在旧版开启键盘动效，升级后默认显示真实按键。可在「键鼠动效」中关掉「显示真实按键」，以后会记住你的选择。
- **启动兼容** 当旧版 Windows 10 缺少窗口 DPI 接口时，改用显示器缩放信息。配置文件结构异常时使用默认值，跳过预设中的空项。
- **启动排查** 手动启动后若在初始化时遇到未处理的界面异常，退出时会提示失败阶段和错误码。可运行随包的「StartupCheck.cmd」进行离线检查，无需管理员权限。
- **设置分层** 在「指针外观」中先选预设、大小和主色，按需展开「配色与描边」。鼠标点击、滚轮和键盘集中到「键鼠动效」，兼容与诊断选项移到「系统设置」的折叠分组。右侧滚动时可继续查看左侧预览。托盘里的更多功能收进「更多选项」。
- **使用统计** 首次使用时只显示统计说明和开关。键盘与鼠标可单独开启，关闭后已有记录仍可查看。
- **原生指针重叠** 在桌面或辅助显示已接管时，定期检查当前系统指针是否仍然透明。若其他程序重新加载了系统指针，只修复实际恢复显示的项目。暂停、游戏避让和自绘指针不参与修复。
- **开始菜单动效恢复** 系统界面短暂遮挡辅助窗口、首帧超时或原生动画绘制失败后，保留备用指针并自动重试。确认新画面可见后再切换。
- **Win 键与开始菜单** 过滤无效的键盘输入和按住 Win 时的重复按下事件。打开菜单、切换显示层时，已有的键帽和飞散字符继续在原位置播放。
- **指针大小** 统一备用指针、原生动效和新安装的静态指针方案的尺寸处理，按所在显示器缩放绘制，减少系统再次拉大图案的情况。
- **系统界面** 改善开始菜单、搜索、弹出窗口间的过渡。关闭备用指针时，进入开始菜单和搜索区域会交还系统指针。
- **超分避让** 识别 Lossless Scaling 和 Magpie 的实际缩放窗口，恢复系统指针。关闭缩放后自动恢复动效。其他工具可在「系统设置 → 应用排除与兼容」中指定进程。
- **Winlator 兼容模式** 统一按虚拟桌面坐标跟踪指针和按键动效。该模式仍为实验性功能。

### 使用提示

部分网页和自定义密码框不能自动识别。输入密码、验证码或共享屏幕前，请关闭「显示真实按键」。

首次使用请下载 `MorphCursor-7.3.8-windows-x64.zip` 并完整解压，双击 `MorphCursor.exe` 即可运行。v7.3.1 及以上版本可在「系统设置」中检查更新。应用内更新只替换主程序，需要 `StartupCheck.cmd` 时请下载完整压缩包。

如果双击后没有反应，请运行解压目录中的 `StartupCheck.cmd`，反馈结果码、Windows 版本及具体表现。检查通过仅表示 DPI、配置读取和离屏绘制可用，未覆盖实际指针接管。

### English

- Find click, wheel and keyboard effects together, expand advanced controls as needed, and keep the live preview in view.
- Improved animation recovery, pointer sizing and keycap continuity across Windows menus. Added detection for Lossless Scaling and Magpie output windows.
- Keyboard effects remain off by default. If you already enabled them, the upgrade shows key labels by default. Turn off **显示真实按键** under **键鼠动效** before entering sensitive information or sharing your screen. The preference persists.
- Added an older Windows DPI fallback and recovery from malformed settings. Extract the full x64 ZIP to run `StartupCheck.cmd` for offline diagnostics.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.7...v7.3.8)

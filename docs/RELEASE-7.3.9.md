## MorphCursor 7.3.9 · Windows x64

### 本版更新

- **中英文界面与排版** 设置窗口右上角支持一键切换简体中文与 English，托盘菜单、使用统计与更新说明弹窗同步切换。重构顶部导航与窄窗口响应式排版，修复部分文字截断。
- **键盘按住模式** 键盘动效新增按住行为切换，可选「蓄力」或「连续冒出」（支持 2–24 次/秒频率调节，并加入点按保护延迟避免误连发），左侧实时预览同步呈现。
- **键帽蓄力与弹跳** 弹出键帽按住时在原地压紧并伴随细腻微颤，按住越久弹得越高，靠近屏幕上沿自动贴边保护；多个按键可独立按住与释放，快速点按保留完整动画。
- **飞散字符、碎片与反弹** 每次按键以随机初速飞出单个字符，高速飞行时持续从后方脱落闪亮小碎片；按住蓄力先将速度提升至 4000 DIP/s 上限，继续按住保持极速并延长存在时间（最高 3 秒），碰到屏幕边缘可弹性反弹。
- **截图时隐藏指针** 系统设置新增「截图与录屏时隐藏指针」开关（默认开启，Windows 10 2004 及以上生效），使用 PixPin 等截图工具时不再误把动画指针截入画面。
- **寻找指针保持与眩晕** 新增放大后保持时长设置（支持 0.3–5 秒定时保持或「移动鼠标后缩小」，移动时平滑回弹）。连续晃动触发小星星后，停手会短暂延续眩晕余韵。
- **任务视图与静态主题** Win+Tab 界面优先通过系统指针显示主题，关闭备用指针时交还 Windows 指针。静态主题的后台运行与忙碌指针改用与动效起始帧一致的短线（已安装静态主题的用户可在设置中重新应用一次）。
- **超分与兼容修复** 扩展 Magpie Experimental 超分窗口识别，改进兼容层与虚拟环境下的桌面状态检测。

### 使用提示

首次使用请下载 `MorphCursor-7.3.9-windows-x64.zip` 并完整解压，双击 `MorphCursor.exe` 即可运行。v7.3.1 及以上版本可在「系统设置 → 检查更新」中一键热更新。

若你在之前版本安装过「系统指针主题」，升级后请在「系统设置 → 系统指针主题」重新应用一次以同步最新的后台运行与忙碌指针样式。若你已安装本地 UIAccess 组件并希望在开始菜单/高权限界面也启用截图隐藏，可在「系统设置 → 开始菜单与任务栏」重新安装一次组件。

### English

- **Bilingual UI & responsive layout** Switch between Simplified Chinese and English right from the Settings header, updating the tray menu, statistics, and release notes together. Rebuilt the top bar and narrow-window layout to prevent clipping.
- **Keyboard hold modes** Choose between **Charge** and **Auto-repeat** (2–24 /s with tap-hold delay to prevent accidental double triggers) for keyboard effects, mirrored in the live preview.
- **Charged keycaps** Keycaps compress in place with subtle charge tremor and launch higher the longer you hold, automatically bounded by the monitor top edge. Multiple keys hold and release independently.
- **Scattered glyphs, debris & bounce** Each tap launches a glyph at an organic speed, shedding sparkling debris fragments when fast. Holding ramps speed up to 4000 DIP/s, then extends flight duration up to 3 seconds while bouncing cleanly off monitor edges.
- **Hide pointer in screenshots** Added a toggle in System Settings (on by default on Windows 10 2004+) to exclude the overlay from screenshot and screen-recording tools such as PixPin.
- **Finder hold & dizzy afterglow** Keep the enlarged pointer for 0.3–5 seconds or until you move the mouse again with a smooth spring return, and let dizzy stars linger briefly after shaking stops.
- **Task view & static themes** Win+Tab prefers the themed system cursor, and static background/busy cursors now match the animated short-line start frame. Reapply your static theme once if already installed.
- **Scaling & compatibility** Expanded Magpie Experimental scaling window detection and hardened desktop-switch detection under compatibility layers.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.8...v7.3.9)

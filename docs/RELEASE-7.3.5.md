## MorphCursor 7.3.5 · Windows x64

### 本版更新

- **系统菜单** 开启 UIAccess 后，开始菜单、任务栏和 Alt+Tab 上的指针动画跟随主刷新率，减少重复限帧导致的卡顿。
- **备用指针** 调整逐帧绘制节奏，减少图像转换。高负载时自动降低重绘频率，保留点击与回弹。
- **轻量模式** 在「运动手感」里开启后，桌面和辅助显示最高 60 帧，原生备用指针最高 30 帧。关闭后恢复原刷新率。
- **资源占用** 减少重复绘制、临时位图和计时器唤醒。静止后停止更新指针图像。
- **系统指针兼容** 后台忙碌指针会沿用同主题的旋转线条，不再退化成静止开口圆环。
- **多屏显示** 混合缩放的扩展屏优先使用物理指针坐标，减少跨屏边缘的跳变。
- **系统菜单稳定性** 合并短时的系统界面切换，减少备用指针闪烁和重复重载。
- **托盘** 新增「显示托盘图标」开关。关闭后程序仍在后台运行，再次启动 MorphCursor 可打开设置。
- **Excel 窗口边框** 垂直缩放指针改为即时切换，避免移动到顶部边框时仍停留在箭头形状。

### 使用与兼容性

轻量模式默认关闭，适用于所有预设。已有的 UIAccess 辅助组件可以继续使用。关闭托盘图标后，重新运行 MorphCursor.exe 可以再次打开设置。

### English

- **Shell performance** UIAccess and the native fallback now use one paced render path, with lower conversion and timer overhead when the pointer is still.
- **Pointer compatibility** AppStarting keeps the themed rotating line. Mixed-DPI desktops use physical cursor coordinates, and short Shell transitions are coalesced to reduce flicker.
- **Settings** Add a Show tray icon switch. Excel's top window border changes to the vertical resize pointer immediately.

The low-power option is off by default. Existing UIAccess helper installations remain usable. If the tray icon is hidden, run MorphCursor.exe again to open Settings.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.4...v7.3.5)

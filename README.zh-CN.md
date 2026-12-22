# MorphCursor

[English](README.md) | [简体中文](README.zh-CN.md)

<img src="assets/morphcursor-banner.png" alt="MorphCursor：灵敏、灵动的 Windows 指针伴侣" width="800">

MorphCursor 是一个实验性的 Windows 动态指针覆盖层。它以 Windows 的真实指针位置和命中测试为准，在不拦截点击的前提下绘制平滑、可配置的动画指针，并根据链接、文本、缩放、等待及左右键状态切换外观。

> [下载 MorphCursor 7.2.4（Windows x64）](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.2.4)。在 Win+S 搜索面板，以及开始菜单打开时右键单击开始按钮弹出的菜单上，现可显示与主题匹配的备用指针。

## 主要功能

- 透明、置顶、不抢焦点、鼠标可穿透的覆盖窗口。
- 读取全局指针位置和当前 Windows `HCURSOR`，识别常见指针状态。
- 支持 V 形、切角箭头、柔和圆点和 Windows 经典动态四套预设。
- 30–240 Hz 可调刷新率，支持高刷新率屏幕。
- 弹簧跟随、二维方向惯性、速度拉伸及停止后的克制回弹。
- 7.1.4 将热点作为固定机械锚点，并用带正负方向的拖拽矩阵替代旋转和无符号轴向缩放：向右、向左、向上、向下移动都会让主体严格向相反方向滞后；普通移动在默认强度下清晰可见，强度上限提高到 1.5，最大拖拽限制为 12 px。
- 不使用淡入淡出的连续形态过渡：折叠、挤压、旋转、圆弧闭合和轮廓膨胀。
- 每个预设拥有独立的左右键动画与颜色渐变。
- 文本、链接、缩放、禁止、等待和后台工作等状态拥有对应形态。
- 遇到网页放大镜、设计软件画笔、裁剪、钢笔等自定义系统指针时，自动让出覆盖层，避免两个指针重合。
- 开始菜单、任务栏、通知区域、任务预览及“打开方式”界面使用与主题匹配的静态系统备用指针。
- 7.1.5 识别新版 Windows 11 的 `ShellHost`，在网络、音量、蓝牙和媒体控制所在的“快速设置”浮层中使用 DPI 自适应的系统备用指针。
- 7.1.6 修复开始菜单与 WinX 菜单叠加、非箭头 Shell 状态不可见等问题，换用新的极简图标与横幅，并以暖白、细线和薄荷绿重新设计设置界面。
- 7.1.7 为 Ctrl+Alt+Delete 打开的 Windows 安全桌面和 Ctrl+Alt+Tab 任务切换界面增加原生主题备用指针，并自动备份、恢复用户原来的系统指针方案。
- 7.1.8 改为监听 Windows 桌面切换事件，在安全桌面真正启用后立即安装原生主题指针，修复安全界面继续沿用透明系统指针的问题。
- 7.1.9 将锚定甩动强度范围扩大到 5×，保留原来 0–1.5× 的手感，并确保热点与实际点击位置不移动。
- 7.2.0 修复管理员/高权限窗口（UIPI）与任务管理器指针隐身、多实例冲突、句柄泄漏及滑块防抖卡顿；重构防坍缩顶点级惯性与径向等面积拉伸；增加静止自动休眠、全屏自动避让、点击热点吸附防偏、可中断平滑反转、完整左/中/右键及全状态微交互反馈，并在设置界面内置“交互试验场”。
- 每个预设独立记忆大小、颜色、描边、惯性和动画参数，并可单独恢复默认值。
- 原生色谱选择器、开机启动、主题导入与导出、性能诊断。
- `Ctrl+Alt+M` 全局应急快捷键，可立即暂停动态指针并恢复 Windows 指针。
- 不注入游戏或其他进程，不拦截应用输入。
- 7.1 已彻底移除拖尾绘制和拖尾设置；旧主题中的相关字段会被安全忽略。

内部的 `NeonTrail` 枚举名仅用于兼容旧主题，界面中显示为“切角箭头”，不会再产生拖尾。

## 系统要求

- Windows 10 或 Windows 11，x64。
- 使用官方自包含版本时，无需另外安装 .NET。
- 从源码构建需要 .NET 8 SDK。

## 下载与使用

1. 在 [Releases](https://github.com/WinterKk2/MorphCursor/releases) 下载最新的 `windows-x64.zip`。
2. 完整解压 ZIP，不要直接在压缩包内运行。
3. 便携使用可直接运行 `MorphCursor.exe`；需要安装到当前用户时，双击 `Install.cmd`。
4. 升级前请先从托盘退出旧版本。

安装脚本只写入当前用户目录，不要求管理员权限。它会创建开始菜单快捷方式和 Windows 已安装应用条目。`Uninstall.cmd` 默认保留个人预设和设置。

## 从源码构建

```powershell
dotnet build MorphCursor.sln
dotnet run --project src/MorphCursor.App/MorphCursor.App.csproj
```

启动后会打开设置窗口。关闭设置窗口不会退出程序；可双击托盘图标再次打开。若希望静默启动，可使用：

```text
MorphCursor.exe --start-minimized
```

## 配置文件

首次运行默认值位于随程序附带的 `settings.json`。用户修改会自动保存到：

```text
%LOCALAPPDATA%\MorphCursor\settings.json
```

各预设的独立参数保存在：

```text
%LOCALAPPDATA%\MorphCursor\preset-profiles.json
```

主要配置示例：

```json
{
  "preset": "VibeMinimal",
  "baseStyle": "Chevron",
  "refreshRate": 144,
  "followFrequency": 24,
  "dampingRatio": 0.94,
  "cursorSize": 0.74,
  "accentColor": "#7CE4C5",
  "rightClickColor": "#FF8E7B",
  "strokeWidth": 2.0,
  "linkStyle": "Circle",
  "hideNativeCursor": true,
  "shellCursorFallback": true,
  "autoStart": false,
  "animationRevision": 3,
  "transitionSpeed": 9,
  "velocityStretchStrength": 0.22,
  "inertiaSpeed": 12,
  "showDiagnostics": false
}
```

启动时会把无效或过大的数值限制在安全范围内。旧主题中的手型链接指针会自动迁移为简约圆圈。

## 指针隐藏与兼容性

启用“隐藏系统指针”后，普通桌面区域使用透明系统指针，只显示 MorphCursor 动画覆盖层。进入开始菜单、任务栏等受保护的 Shell 区域时，软件会切换到与当前主题、大小和显示器 DPI 匹配的静态系统指针。

应用提供非标准原生指针时，MorphCursor 会暂时隐藏覆盖层，让网页放大镜、设计工具画笔、裁剪和画布指针保持可见。

任何时候都可按 `Ctrl+Alt+M` 暂停 MorphCursor。正常退出、已处理的异常及下次启动恢复流程都会尝试还原 Windows 指针方案。

## 安全与游戏兼容

MorphCursor 是桌面外部覆盖层，不会注入 DirectX、OpenGL 或 Vulkan 进程，也不用于绕过反作弊系统。独占全屏、受保护应用或不支持桌面覆盖层的软件中，建议先使用快捷键暂停。

## 开源与贡献

- [中文贡献指南](CONTRIBUTING.zh-CN.md)
- [中文支持说明](SUPPORT.zh-CN.md)
- [中文安全策略](SECURITY.zh-CN.md)
- [中文架构说明](docs/ARCHITECTURE.zh-CN.md)
- [更新记录](CHANGELOG.md)

## 许可证

[MIT](LICENSE)

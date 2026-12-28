<h1 align="center">MorphCursor</h1>

<p align="center">
  四款 Windows 动态指针，左、中、右键的动效可以自由搭配，松开后的回弹力度也能调。
</p>

<p align="center">
  <a href="https://github.com/WinterKk2/MorphCursor/releases/latest"><strong>下载 Windows x64 版</strong></a>
  &nbsp;·&nbsp; <a href="CHANGELOG.md">更新记录</a>
  &nbsp;·&nbsp; <a href="README.md" lang="en">English</a>
</p>

**[v7.3.8](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.8)** 重新整理设置菜单，改善系统界面的指针显示，新增离线启动检查。v7.3.1 及以上版本可以[直接更新](#检查和安装更新)。

![MorphCursor 7.3.0 四款指针同步演示左、中、右键按压与回弹、拖选文字、点击链接和调整窗口宽度](assets/morphcursor-presets.zh-CN.gif)

**四款指针同步对比。** 先看左键。V 形指针收短左臂，切角箭头收起左角，柔和圆点缩小，Windows 经典的两翼向箭杆合拢。

*动图使用程序自身的绘制代码和默认按键分配。四款指针接收同一组模拟输入，画面做了放大和慢放。点击链接时分别展示手形和圆环两种样式。*

## 快速上手

支持 **Windows 10 / 11 x64**，无需另装 .NET。

**视频超分**　检测到 Lossless Scaling 或 Magpie 的缩放画面时，MorphCursor 会交还系统指针。关闭缩放后自动恢复。若使用其他超分工具或仍有双指针，可在「系统设置 → 应用排除与兼容」填入播放器的进程名（如 `mpv.exe`），此时该播放器在前台时都会避让。

**Winlator、Wine、虚拟机与远程桌面（实验性）**　遇到容器全屏后动画停止、闪烁或错位时，可在「系统设置 → 应用排除与兼容」手动开启「Winlator 兼容模式」。使用虚拟桌面坐标，桌面和辅助显示最高 60 帧，原生备用指针最高 30 帧，暂时关闭普通全屏自动避让。已识别的英雄联盟对局和应用自绘指针仍会避让。关闭后恢复原设置。尚未在安卓设备上实测，容器外的指针合成与坐标映射仍可能影响显示。反馈时请附 Winlator 与 Wine 版本、容器分辨率、缩放比例和复现位置。详见 [#6](https://github.com/WinterKk2/MorphCursor/issues/6)。

1. 在[最新发布页](https://github.com/WinterKk2/MorphCursor/releases/latest)下载文件名以 `-windows-x64.zip` 结尾的压缩包，完整解压。
2. 双击 `MorphCursor.exe` 即可免安装运行。如果想把程序装到当前用户的开始菜单，运行 `Install.cmd`，然后从开始菜单启动。
3. 在设置里选一套预设，在左侧预览下方拖选文字。再把指针移到「链接」上，变形到一半时移开，看看轮廓怎么收回来。

**按 `Ctrl+Alt+M` 暂停动画并使用当前主题的静态指针，再按一次继续。** 关闭设置窗口后，程序会留在系统托盘。双击托盘图标重新打开设置，右键选择「退出」可完全关闭程序并恢复原来的 Windows 指针。也可以在系统设置中关闭托盘图标，之后再次运行 MorphCursor.exe 打开设置。

## 滚轮、键盘与按键统计

在「指针外观」中，可以给 14 种指针分别设置大小。在「键鼠动效」中可以开启滚轮拉扯，选择弹出键帽或飞散字符。键盘动效默认关闭。启用动效后默认显示键名，关闭「显示真实按键」会改用空白键帽或随机符号。重启或切换样式都会保留你的选择。部分密码框无法自动识别，输入敏感信息或共享屏幕前请关闭此选项。

「使用统计」里的键盘和鼠标统计默认关闭，可分别开启。首次开启后显示图表，关闭后仍可查看已有记录。支持今日与累计数据、按键热力图、常用键排行、五个鼠标按键和四向滚轮计数。屏幕路程按指针采样位置累计像素。桌面路程按鼠标相对位移和当时的 DPI 估算，自动识别有线罗技 G502 HERO，其他鼠标可手填备用 DPI。无法确定 DPI 的时段只统计屏幕路程。

正式版在本机的 `%LOCALAPPDATA%\MorphCursor\key-statistics.json` 中保存各键次数、距离汇总、日期和设置，不保存按键顺序、输入文本、点击位置或轨迹。关闭开关会保留历史统计，可在对应设备页单独清空。

## 寻找指针

在桌面上快速左右或上下往返晃动鼠标。甩得越快，指针越大，停手后会弹回原来的大小。连续晃动约 1.2 秒，指针周围还会冒出小星星。点击或按键时指针会快速收回，点击照常生效。

在「寻找指针」里点「轻甩预览」和「快甩预览」，对比速度和倍率。放大上限可选 2～7 倍，默认 7 倍。果冻弹性有轻弹、Q 弹和超弹三档。可以单独关闭星星，或关闭整个功能。四款指针共用这些设置。

单向移动、画一圈、按住鼠标拖动和全屏时不会触发。

## 指针配色

在「指针外观」中可以设置主色。展开「配色与描边」可调整描边和按键动效色。颜色反转会将主色与描边分别取 RGB 反色，保留透明度。内外互换会交换这两个颜色。黑底白边和白底黑边保留原有配色，选择「原色」即可恢复。每套预设单独记忆。

## 检查和安装更新

手动或自动更新成功后，程序会显示本版更新。全屏期间推迟显示。平时可在「系统设置」里点击版本号旁的「本版更新」离线查看。

在「系统设置」或托盘菜单的「更多选项」中选择「检查更新」。发现更高版本后点「立即更新」。下载时可以取消。可选的「自动检查并安装正式版」默认关闭，开启后会在启动或开启约 15 秒后检查，程序持续运行时每隔 24 小时再检查一次。

程序从 [GitHub 最新正式版](https://github.com/WinterKk2/MorphCursor/releases/latest) 获取 Windows x64 包，检查大小、SHA-256 和主程序版本。它只替换当前目录的 `MorphCursor.exe`，不运行安装脚本。请确保目录可写。新进程准备好后，指针短暂保持静态，再由新进程接管，无需手动重启。程序会保留暂停状态、主题和预设。若启动握手失败，程序尝试自动回滚。切换成功后，原主程序保存在同目录的 `MorphCursor.previous.bak`。

试用版会优先升级到同版本号的正式版，不会回退到更早的版本。试用目录中的 `MorphCursor.preview` 标识让更新后的程序继续使用试用配置，避免影响已经安装的正式版。

## 给三个按键搭配动效

在「指针外观」选好预设，再展开「键鼠动效 → 点击动效」。每个键都能从这款指针的三种动作里任选一种，可以重复，也可以单独选「无动效」。鼠标按键的原有功能不变。

下图是**切角箭头的自定义示例**。把动图中的中键和右键动效互换，左键依然收左角，中键改为收右角，右键改为整体收缩。

![切角箭头的三个按键分别设为左角收拢、右角收拢和整体收缩](assets/button-animations.png)

在左侧风景区按住鼠标按键，松开看回弹。两个键选了同一动作时，松开最后一键才会回弹。「恢复默认动效」只重置当前指针的三个按键。

## 调出喜欢的手感

修改会实时生效并自动保存。

| 设置 | 可以这样试 |
| --- | --- |
| 预设外观 | 在 V 形指针、切角箭头、柔和圆点和 Windows 经典动态之间切换。每套预设分别记住大小、颜色、描边、链接样式和运动参数。 |
| 配色与描边 | 分别选「主色」和「按键动效色」，试试雾蓝配陶土红。 |
| 运动手感 → 松开回弹 | 用同一种动作试试关闭、1 倍和 4 倍。关闭后指针平滑复位。按压深度相同时，4 倍势能对应约 2 倍的回弹振幅。 |
| 链接指针样式 | 四套预设都能选「极简圆环」或「灵动手型」，也可以在托盘菜单里切换。 |
| 移动拉伸 | 先调到 `0×` 关掉拉伸，再逐渐加大，最高 `5×`。移动时指针主体会向反方向偏移，实际点击位置仍由 Windows 决定。 |
| 运动手感 | 在「跟随手感」中选择柔和、均衡或灵敏。每套外观独立记忆。在「刷新与性能」中可将刷新率上限设为 30–240 Hz。 |
| 恢复与分享 | 「恢复预设」只重置当前这一套。用「导出主题」保存可分享的 JSON 文件，用「导入主题」加载它。 |

## 为什么有时会切回系统指针？

- **系统菜单**。开始菜单、任务栏及其右键菜单、Win+S、Alt+Tab、微软拼音候选框和部分 Win+G 界面支持同主题备用指针。默认保留箭头和链接的动效，包括摇晃放大。若遇到闪烁，可单独关闭「备用指针保留弹性和按键动效」。
- **可选 UIAccess 辅助显示**。默认关闭，普通备用指针无需安装组件。首次本地安装须主动确认管理员授权，会在本机受信任根证书库添加一张自签名代码签名证书，影响所有用户。自动更新不会安装组件或证书。[了解原理和移除步骤](https://github.com/WinterKk2/MorphCursor/blob/main/docs/UIAccess.zh-CN.md)。
- **系统指针主题**。在「系统设置 → 系统指针主题」中可以一键安装当前主题的静态 `.cur` 指针。MorphCursor 退出后 Windows 仍会使用这个主题，原方案的注册表值备份在 `%LOCALAPPDATA%\MorphCursor`，可随时点击「还原 Windows 指针」。安装和还原只修改当前用户，不需要管理员权限。动态甩动、弹性和按键动效仍需要 MorphCursor 运行。
- **画笔、放大镜等自定义指针**。遇到无法识别的指针时，MorphCursor 会暂时隐藏动画，让你看清应用自己的工具形状。
- **全屏游戏和视频**。默认开启「全屏游戏与视频时自动避让」。MorphCursor 使用鼠标可穿透的桌面覆盖层，不向其他进程注入代码。遇到不兼容的游戏或受保护应用，可以按 `Ctrl+Alt+M` 手动暂停。

全屏避让、暂停动画或备用画布尺寸超限时，使用当前主题的静态指针。游戏自己绘制的指针不受此设置控制。关闭「隐藏 Windows 原生指针」后，程序保留原生指针。

若主进程异常结束，独立的恢复进程会尝试立即还原原来的 Windows 指针。若已主动安装静态主题，退出或崩溃后保留该主题。若安装、更新或还原中断，恢复进程会尝试回到操作前的方案。如果两个进程同时结束或电脑断电，请重新启动 MorphCursor，再从托盘退出以完成还原。

如果指针消失，请先暂停 MorphCursor。快捷键无效时，可从托盘菜单暂停或退出。[反馈问题](https://github.com/WinterKk2/MorphCursor/issues/new?template=bug_report.yml)时，请附上 Windows 版本、屏幕缩放比例、当前预设和复现步骤。

## 安装与配置

<details>
<summary>校验下载、升级与卸载</summary>

在下载目录打开 PowerShell，运行以下命令。找到对应 ZIP 的 SHA-256 值，与发布页上同名 `.zip.sha256` 文件中的值比对。

```powershell
Get-FileHash .\MorphCursor-*-windows-x64.zip -Algorithm SHA256
```

从 7.3.0 或更早版本手动升级时，请先从托盘退出旧版，把新压缩包解压到新文件夹。使用安装版时，再运行新版的 `Install.cmd`。脚本只为当前 Windows 用户安装。

已主动安装的静态指针和还原备份会独立保留。如需一并移除，请在卸载前选择「系统设置 → 系统指针主题 → 还原 Windows 指针」。如果安装了本地 UIAccess 组件，请先在「系统设置 → 开始菜单与任务栏」中选择「卸载组件和证书」。退出程序后，再到 Windows「已安装的应用」中卸载，或运行 `Uninstall.cmd`。两种方式默认都会保留个人设置和预设。

</details>

<details>
<summary>配置文件、主题格式与开机启动</summary>

便携版和安装版共用 `%LOCALAPPDATA%\MorphCursor\` 下的配置文件。

| 文件 | 保存的内容 |
| --- | --- |
| `settings.json` | 当前设置。首次启动时读取[随程序附带的默认配置](https://github.com/WinterKk2/MorphCursor/blob/main/src/MorphCursor.App/settings.json)。 |
| `preset-profiles.json` | 每套预设各自的调整记录。 |

`hideNativeCursor` 对应「隐藏 Windows 原生指针」，`shellCursorFallback` 对应「系统界面使用备用指针」，两者默认开启。全屏避让、点击瞬间热点吸附、开机启动和性能信息也由所有预设共用。

主题会保存三个按键的动效和回弹势能。旧主题中缺少这些字段时，左、中、右键依次使用 `Primary`、`Squeeze`、`Secondary`，势能默认为 `1`。按键设为 `None` 可单独关闭动效。

导出的 JSON 主题包含格式版本、名称和设置。下面的示例使用 V 形指针，悬停在链接上时变为手形。

```json
{
  "schemaVersion": 1,
  "name": "V 形指针与手形链接",
  "settings": {
    "preset": "VibeMinimal",
    "baseStyle": "Chevron",
    "linkStyle": "Hand"
  }
}
```

`linkStyle` 支持 `Circle`（圆环）和 `Hand`（手形）。旧主题中的 `NeonTrail` 对应切角箭头，导入时会忽略已移除的拖尾参数。

开启「登录 Windows 后自动启动」后，程序会在登录时直接进入托盘。移动便携版后，从新位置启动一次即可更新启动项。也可以用 `MorphCursor.exe --start-minimized` 直接启动到托盘。

</details>

## 从源码构建

在 Windows 上安装 .NET 8 SDK 后，从仓库根目录依次构建、运行测试并启动程序。

```powershell
dotnet build MorphCursor.sln -c Release
dotnet run --project tests/MorphCursor.SmokeTests/MorphCursor.SmokeTests.csproj -c Release --no-build
dotnet run --project src/MorphCursor.App/MorphCursor.App.csproj -c Release --no-build
```

[架构说明](https://github.com/WinterKk2/MorphCursor/blob/main/docs/ARCHITECTURE.zh-CN.md) · [贡献指南](https://github.com/WinterKk2/MorphCursor/blob/main/CONTRIBUTING.zh-CN.md) · [获取支持](SUPPORT.zh-CN.md) · [安全策略](SECURITY.zh-CN.md) · [MIT 许可证](LICENSE)

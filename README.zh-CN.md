<h1 align="center">MorphCursor</h1>

<p align="center">
  给 Windows 鼠标指针装一根弹簧。<br>
  按下时变形，松开时回弹。找不到指针时，晃一晃鼠标就能把它放大。
</p>

<p align="center">
  <a href="https://github.com/WinterKk2/MorphCursor/releases/latest"><strong>下载 Windows x64 版</strong></a>
  &nbsp;·&nbsp; <a href="#mc-scoop">使用 Scoop 安装</a>
  &nbsp;·&nbsp; <a href="CHANGELOG.md">更新记录</a>
  &nbsp;·&nbsp; <a href="README.md" lang="en">English</a>
</p>

<p align="center">
  <img src="assets/four-styles.zh-CN.gif" width="376" alt="四款指针同步演示左键、中键和右键的按压与回弹">
  <img src="assets/shake-to-find.zh-CN.gif" width="376" alt="快速晃动鼠标，紫色箭头随速度放大，持续晃动后冒出星星，停下后缩回原样">
</p>

[快速上手](#mc-start) · [寻找指针](#mc-finder) · [检查更新](#mc-updates) · [常见问题](#mc-help) · [卸载](#mc-uninstall)

**按下左键，看看四款指针有什么不同。** V 形指针收短左臂，切角箭头收起左角，柔和圆点缩小，Windows 经典的两翼向内合拢。指针外形会变，点击落点仍由 Windows 决定。

*动图由 MorphCursor 根据模拟输入绘制，指针已放大，部分动作已放慢。[查看拖选文字、悬停链接和调整窗口大小的演示](assets/morphcursor-presets.zh-CN.gif)*

<a name="mc-start"></a>

## 快速上手

MorphCursor 免费开源，支持 **Windows 10 和 11 的 x64 版本**。压缩包内含 .NET 运行时。

1. 打开[最新发布页](https://github.com/WinterKk2/MorphCursor/releases/latest)，在 **Assets** 下下载文件名以 `-windows-x64.zip` 结尾的压缩包，完整解压。
2. 打开解压后的 `MorphCursor` 文件夹。双击 `MorphCursor.exe` 即可免安装运行。想在开始菜单里找到它，可以改用 `Install.cmd` 安装到当前 Windows 账户。
3. 在「指针外观」选一套预设，在「实时预览」里按住「左键」再松开。把鼠标移到「链接」上，趁变形还没结束就移开，看看指针怎么收回来。

在设置窗口右上角点「中文」或「EN」即可切换语言。托盘菜单、使用统计和更新说明会一起切换，重启后保留选择。

| 想做什么 | 怎么操作 |
| --- | --- |
| 暂时关闭动画 | 按 <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>M</kbd>，保留当前主题的静态指针。再按一次恢复动画。 |
| 重新打开设置 | 双击托盘图标。图标隐藏时，再运行一次 `MorphCursor.exe` 就能打开设置，在「系统设置」中可重新勾选「显示托盘图标」。 |
| 完全退出 | 右键单击托盘图标，选择「退出」。关闭设置窗口后，程序仍在后台运行。 |
| 开机启动 | 勾选「系统设置 → 登录 Windows 后自动启动」。如果移动过便携版文件夹，从新位置启动一次即可更新启动项。 |

<a name="mc-scoop"></a>

### 使用 Scoop 安装

已安装 [Scoop](https://scoop.sh/) 的用户可以添加 [MorphCursor 软件源](https://github.com/WinterKk2/scoop-morphcursor)。第一条命令只需运行一次。

```powershell
scoop bucket add morphcursor https://github.com/WinterKk2/scoop-morphcursor
scoop install morphcursor
```

安装后用 Scoop 创建的快捷方式启动。请保持「自动检查并安装正式版」关闭，更新前先从托盘退出，再运行 `scoop update morphcursor`。Scoop 管理的副本无需运行 `Install.cmd` 或 `Uninstall.cmd`。

习惯用 WinGet？[查看微软官方仓库的收录进度](https://github.com/microsoft/winget-pkgs/pull/520695)。

## 调出喜欢的手感

每套预设单独保存大小、配色、描边、链接样式、运动参数和点击动效。修改立即生效，自动保存。「恢复预设」只重置当前这一套。

| 想要的效果 | 可以这样调 |
| --- | --- |
| 只放大打字时的竖线 | 打开「指针外观 → 按形态设置大小」，选「文本」并拖动滑块。14 种形态都可以单独调。点「跟随默认」可取消该形态的单独设置。 |
| 在浅色或深色背景上看清指针 | 展开「指针外观 → 配色与描边」，试试「黑底白边」或「白底黑边」。还可以单独调描边色、粗细和按键动效色。 |
| 让链接指针变成手形 | 在「指针外观 → 链接指针样式」里把「极简圆环」换成「灵动手型」。 |
| 想让指针更跟手 | 在「运动手感 → 跟随手感」选「灵敏」。想减少拉扯或回弹，可分别调低「移动拉伸」和「松开回弹」，调到 0 可关闭对应效果。 |
| 降低资源占用 | 展开「运动手感 → 刷新与性能」，在 30～240 Hz 之间调节刷新率上限。开启「轻量模式」后最高为 60 Hz。 |
| 给左、中、右键搭配不同动作 | 展开「键鼠动效 → 点击动效」。每个键都能选一种动作，允许重复，也可以单独选「无动效」。 |

例如，选「切角箭头」后，给左键设「左角收拢」，中键设「右角收拢」，右键设「整体收缩」。这只改变动画，按键功能照旧。两个键共用一个动作时，松开最后一键才会回弹。「恢复默认动效」只重置当前预设的三个按键。

<details>
<summary>配色与回弹的细节</summary>

「颜色反转」分别反转主色和描边色的 RGB 值，保留透明度和按键动效色。「内外互换」交换主色与描边色。想回到自己调的颜色，选择「原色」。

把「移动拉伸」从 0 调到 5 倍，试着左右移动，看看指针尾部随速度拉长的变化。再用同一个按键对比「松开回弹」的 1 倍和 4 倍。按压深度相同时，4 倍回弹势能对应约 2 倍的回弹幅度。

</details>

<a name="mc-finder"></a>

## 寻找指针

在桌面上快速左右或上下往返晃动鼠标，晃得越快，指针越大。连续晃动约 1.2 秒会冒出星星，停下后星星还会短暂停留。单向划过、画一圈、按住鼠标拖动或全屏时不会触发。

在「寻找指针」里点「轻甩预览」和「快甩预览」，对比两种速度，再按习惯调整。四套预设共用这些设置。

- **放大上限**可选 2～7 倍，默认 7 倍。
- **保持时长**默认约 0.3 秒，也可以选 1、2、3 或 5 秒。选「移动后」，指针会保持放大，直到你再次移动鼠标。点击或按键可以提前让它平滑缩回，点击立即生效。
- **果冻弹性**有「轻弹」「Q 弹」「超弹」三档。只想放大时，取消勾选「持续晃动时冒星星」。

## 滚轮和键盘动效

在「键鼠动效」里打开「滚轮拉扯」，指针会顺着滚动方向轻轻拉长，停下后回弹。开启「键盘动效」后，可以选择「弹出键帽」或「飞散字符」，分别调整大小。

- **按住蓄力**。选「弹出键帽」时，按住按键，键帽会停在原处压紧，松开后弹起。按得越久，弹得越高。选「飞散字符」时，每次松开只飞出一枚字符。蓄力越久，飞得越远，碰到屏幕边缘还会反弹。
- **连续冒出**。按住按键即可连发，可在「连发频率」中设为每秒 2～24 次。

> **键盘动效默认关闭，开启后会显示真实键名。** 部分密码框无法自动识别。输入密码、验证码或共享屏幕前，请关闭「显示真实按键」。关闭后会显示空白键帽或随机符号，重启后也会保留选择。

<details>
<summary>查看「键鼠动效」设置截图</summary>

![键鼠动效设置页，左侧是实时预览，右侧可切换显示真实按键、键帽大小和长按方式](assets/effects.zh-CN.png)

</details>

## 使用统计

键盘和鼠标统计默认都关闭，可以只开其中一项。开启后可查看今日与累计次数、按键热力图、常用键排行、五个鼠标按键和四个方向的滚轮计数。输入敏感信息前，建议同时关闭键盘统计。

- **屏幕路程**根据采样到的指针位置累计，单位是像素。
- **桌面路程**根据鼠标相对位移和当时的 DPI 估算。程序能自动读取有线罗技 G502 HERO 的 DPI，其他鼠标可手动填写「备用鼠标 DPI」。没有可用 DPI 的时段只累计屏幕路程。

正式版在本机的 `%LOCALAPPDATA%\MorphCursor\key-statistics.json` 中保存各键次数、距离汇总、日期和设置，不记录输入文本、按键顺序、点击位置或移动轨迹。关闭统计会保留已有数据。需要清空时，分别选择「清空键盘统计」或「清空鼠标统计」。

<details>
<summary>配置文件与主题分享</summary>

正式版的便携副本和安装副本共用 `%LOCALAPPDATA%\MorphCursor\` 下的设置。`settings.json` 保存当前配置，`preset-profiles.json` 保存各套预设的调整记录。首次启动时，程序读取[随附的默认配置](https://github.com/WinterKk2/MorphCursor/blob/main/src/MorphCursor.App/settings.json)。

`hideNativeCursor` 对应「隐藏 Windows 原生指针」，`shellCursorFallback` 对应「系统界面使用备用指针」，默认都开启。全屏避让、点击对齐、开机启动和性能信息由所有预设共用。运行 `MorphCursor.exe --start-minimized` 可以直接启动到托盘。

用「导出主题」保存 JSON，再用「导入主题」加载。下面的示例使用 V 形指针，悬停在链接上时变为手形。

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

旧主题缺少动效设置时，`leftButtonAnimation`、`middleButtonAnimation`、`rightButtonAnimation` 和 `releaseBounceEnergy` 分别默认为 `Primary`、`Squeeze`、`Secondary` 和 `1`。按键设为 `None` 可单独关闭动效。

</details>

<a name="mc-updates"></a>

## 检查和安装更新

**v7.3.1 及以上的便携版和安装版**可以在「系统设置 → 检查更新」中检查新版本，也可以右键单击托盘图标，选择「更多选项 → 检查更新」。发现新版本后点「立即更新」，程序会自动切换并保留主题、预设和暂停状态。通过 Scoop 安装的副本请[用 Scoop 更新](#mc-scoop)。

「自动检查并安装正式版」默认关闭。开启后，程序会在启动约 15 秒后检查一次，持续运行时每隔 24 小时检查一次。更新成功后会弹出本版更新说明，全屏时推迟显示。也可以在「系统设置 → 本版更新」离线查看。

如果在 [v7.3.9](https://github.com/WinterKk2/MorphCursor/releases/tag/v7.3.9) 之前安装过静态指针主题，升级后点一次「系统设置 → 系统指针主题 → 更新当前主题」，即可同步新版的忙碌和后台忙碌指针。

<details>
<summary>校验下载、手动升级与更新失败后的恢复</summary>

在下载目录打开 PowerShell，运行下面的命令，将对应 ZIP 的哈希值与发布页上同名 `.zip.sha256` 文件中的值比对。

```powershell
Get-FileHash .\MorphCursor-*-windows-x64.zip -Algorithm SHA256
```

从 7.3.0 或更早版本升级，或需要手动更新时，先从托盘退出旧版，再把新 ZIP 完整解压到新文件夹。便携版直接运行新的 `MorphCursor.exe`，安装版运行新版 `Install.cmd`。

程序内更新会校验压缩包大小、GitHub 提供的 SHA-256 和主程序版本，只替换当前目录的 `MorphCursor.exe`。请确保目录可写。切换时短暂保留静态指针。若新进程启动失败，程序会尝试回滚。更新成功后，旧版主程序保存在同目录的 `MorphCursor.previous.bak`。

试用版可升级到同版本号的正式版。试用目录中的 `MorphCursor.preview` 标识会让更新后的副本继续使用独立配置。

</details>

<a name="mc-help"></a>

## 常见问题

**指针不见了，怎么恢复？**

先按 `Ctrl+Alt+M` 暂停，快捷键无效时从托盘菜单暂停或退出。程序意外关闭时，独立的恢复进程会尝试立即撤销临时更改。若两个进程一起结束或电脑断电，请重新启动 MorphCursor，再从托盘退出。如果你[主动安装了静态主题](#mc-theme)，退出后仍会保留该主题。

**双击后打不开怎么办？**

先确认已完整解压，再双击 `StartupCheck.cmd`。它会在本机检查屏幕缩放、设置和窗口绘制，不改动系统指针。可对照[结果码说明](SUPPORT.zh-CN.md)排查。[反馈问题](https://github.com/WinterKk2/MorphCursor/issues/new?template=bug_report.yml)时，请附上结果码、软件版本、Windows 版本、缩放比例、当前预设和复现步骤。

**为什么录屏里看不到动效？**

「系统设置 → 截图与录屏时隐藏指针」默认开启，在 Windows 10 2004 及以上版本和支持此功能的捕获工具中生效。录制演示前关掉它，先试录一小段，确认指针和键盘动效是否符合预期。

<details>
<summary>开始菜单、任务栏、Alt+Tab 和输入法上的指针</summary>

在「系统设置 → 开始菜单与任务栏」中开启「系统界面使用备用指针」，开始菜单、任务栏右键菜单、搜索、Alt+Tab、部分输入法候选框和游戏栏会使用同主题的备用指针。任务视图（Win+Tab）优先显示系统指针。箭头和链接指针支持晃动放大，尺寸受 Windows 指针画布限制。遇到闪烁时，可先关闭「备用指针保留弹性和按键动效」，改用静态备用指针。

「优先使用 UIAccess 辅助显示」默认关闭。安装可选的显示组件需要管理员授权，并会将一张自签名代码签名证书加入本机的受信任根证书库，影响所有用户。自动更新不会安装组件或证书。关闭开关只会停用组件，需要彻底移除时选择「卸载组件和证书」。[查看 UIAccess 原理和移除步骤](https://github.com/WinterKk2/MorphCursor/blob/main/docs/UIAccess.zh-CN.md)

</details>

<details>
<summary>全屏游戏、画笔工具、视频超分和双指针</summary>

「全屏游戏与视频时自动避让」默认开启。普通全屏避让时显示静态主题指针，游戏、画笔和放大镜等工具自己绘制的指针仍可显示。MorphCursor 用鼠标可穿透的桌面窗口绘制动画，不向其他进程注入代码。

检测到 Lossless Scaling 或 Magpie 的缩放画面时，程序会暂时交还系统指针。如果其他应用里出现双指针，在「系统设置 → 应用排除与兼容」中填入进程名，例如 `mpv.exe`，多个名称用逗号分隔。此后只要该程序在前台，MorphCursor 就会避让。

</details>

<details>
<summary>Winlator、Wine、虚拟机和远程桌面</summary>

如果在容器中全屏后动画停止、闪烁或错位，可在「系统设置 → 应用排除与兼容」开启「Winlator 兼容模式 · 实验性」。该模式使用虚拟桌面坐标，桌面和辅助显示最高 60 帧，备用指针最高 30 帧，并暂停普通全屏避让。已识别的英雄联盟对局和应用自绘指针仍会避让。关闭后恢复原设置。

尚未在安卓设备上实测。若遇到问题，请在 [Issue #6](https://github.com/WinterKk2/MorphCursor/issues/6) 补充 Winlator 与 Wine 版本、容器分辨率、缩放比例和复现步骤。

</details>

<a name="mc-theme"></a>

## 退出后保留主题

选择「系统设置 → 系统指针主题 → 安装当前主题」，即可为当前 Windows 账户安装 15 个静态指针，无需管理员权限。退出或卸载后，Windows 仍使用这套外观。回弹、点击动效和晃动放大需要 MorphCursor 运行。

调整颜色或大小后，点「更新当前主题」即可同步，同时保留首次安装前的备份。想换回原来的 Windows 指针方案，点「还原 Windows 指针」。

<a name="mc-uninstall"></a>

## 卸载

如果想一起移除静态主题，先点「系统设置 → 系统指针主题 → 还原 Windows 指针」。安装过 UIAccess 的用户，请先点「系统设置 → 开始菜单与任务栏 → 卸载组件和证书」。然后按安装方式操作。

| 安装方式 | 卸载步骤 |
| --- | --- |
| 解压后直接运行的便携版 | 如果开启过「登录 Windows 后自动启动」，先关闭它。从托盘退出后，删除解压出来的文件夹。 |
| 用 `Install.cmd` 安装 | 从托盘退出，在 Windows「设置 → 应用」中卸载 MorphCursor，或运行 `Uninstall.cmd`。卸载程序会清除开机启动项，默认保留个人设置和预设。 |
| 用 Scoop 安装 | 如果开启过「登录 Windows 后自动启动」，先关闭它。从托盘退出后，运行 `scoop uninstall morphcursor`。 |

## 从源码构建

在 Windows 上安装 .NET 8 SDK 后，从仓库根目录依次构建、运行测试并启动程序。

```powershell
dotnet build MorphCursor.sln -c Release
dotnet run --project tests/MorphCursor.SmokeTests/MorphCursor.SmokeTests.csproj -c Release --no-build
dotnet run --project src/MorphCursor.App/MorphCursor.App.csproj -c Release --no-build
```

[架构说明](https://github.com/WinterKk2/MorphCursor/blob/main/docs/ARCHITECTURE.zh-CN.md) · [贡献指南](https://github.com/WinterKk2/MorphCursor/blob/main/CONTRIBUTING.zh-CN.md) · [获取支持](SUPPORT.zh-CN.md) · [安全策略](SECURITY.zh-CN.md) · [MIT 许可证](LICENSE)

## MorphCursor 7.3.7 · Windows x64

### 本版更新

- **按形态调整大小** 箭头、手型、文本、调整大小等 14 种标准指针可分别设置大小。未单独调整的形态跟随默认值，每套预设独立保存。
- **滚轮与键盘动效** 滚动时指针沿滚动方向拉伸再回弹。键盘动效可选「弹出键帽」或「飞散字符」，大小分别调整。连续按键时，每次动效都会从按下时的位置独立散开。
- **按键统计** 可分别开启键盘和鼠标统计，查看今日与累计数据。新增键盘热力图、常用键排行、五键鼠标示意图、四向滚轮统计以及移动距离。
- **移动距离** 显示指针在屏幕上移动的像素数，并根据鼠标 DPI 估算桌面路程。支持自动读取有线罗技 G502 HERO 的当前 DPI，其他鼠标可手填备用 DPI。
- **窗口兼容** 改善普通管理员窗口、输入法菜单及部分第三方候选框上的显示。可按进程名排除应用。区分英雄联盟大厅与对局，窗口化对局也会避让。
- **性能优化** 减少指针变形时的重复计算、全屏避让期间的唤醒，以及统计页和高频鼠标输入的处理开销。保留现有刷新率和动效。

### 使用与隐私

在「运动手感」设置滚轮和键盘动效。键盘动效默认关闭。打开后，键帽默认留空，飞散字符默认使用随机符号。「显示真实按键」仅当次运行生效，切换样式或关闭动效会重置。部分网页和自定义密码框无法自动识别，输入敏感内容或共享屏幕前请关闭真实按键显示。

「按键统计」与动效互相独立。两种统计均默认关闭，分别开启、分别清空。统计文件只在本机保存各键次数、距离汇总、日期和设置，不保存按键顺序、输入文本、点击位置或移动轨迹。长按自动重复只算一次。暂停动画或进入避让状态时暂停统计。

桌面路程只累计有可用 DPI 和相对位移的部分。持续移动时约每两秒复查一次支持的鼠标档位。调整 DPI 只影响后续路程。屏幕像素按采样点累计，快速转弯时可能低估。

「系统设置」新增实验性 Winlator 兼容模式，可限制刷新率并暂停普通全屏避让。尚未在安卓设备上实测。对能识别的安全提示保留静态指针。

### English

- Set sizes independently for 14 pointer shapes. Scroll to stretch the pointer, or try keycaps and scattered symbols that stay at the point of each keystroke.
- Optional keyboard and mouse statistics include heatmaps, button and wheel totals, screen travel and estimated desk distance. Wired Logitech G502 HERO mice support automatic DPI detection. Other mice can use a manual DPI.
- Statistics are off by default and stored locally as aggregates. Showing real keys requires a separate choice each session. Turn it off before entering sensitive text or sharing your screen.
- Improved administrator window and input method support, per-app exclusions, game detection and rendering efficiency. Winlator support is experimental.

[Full diff / 源码改动](https://github.com/WinterKk2/MorphCursor/compare/v7.3.6...v7.3.7)

using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using MorphCursor.Core;

namespace MorphCursor.App;

internal static class Localization
{
    internal static UiLanguage Current { get; set; } = UiLanguage.Chinese;

    public static readonly DependencyProperty IgnoreProperty =
        DependencyProperty.RegisterAttached(
            "Ignore",
            typeof(bool),
            typeof(Localization),
            new PropertyMetadata(false));

    public static bool GetIgnore(DependencyObject obj) => (bool)obj.GetValue(IgnoreProperty);

    public static void SetIgnore(DependencyObject obj, bool value) => obj.SetValue(IgnoreProperty, value);

    private sealed class OriginalValues
    {
        public string? Text;
        public string? Content;
        public string? Header;
        public string? Tag;
        public string? ToolTip;
        public string? AutomationName;
    }

    private static readonly ConditionalWeakTable<DependencyObject, OriginalValues> Originals = new();
    private static readonly Dictionary<string, string> English = new(StringComparer.Ordinal)
    {
        // Top navigation & window chrome
        ["指针外观"] = "Appearance",
        ["运动手感"] = "Motion",
        ["键鼠动效"] = "Effects",
        ["寻找指针"] = "Finder",
        ["使用统计"] = "Stats",
        ["系统设置"] = "System",
        ["试用"] = "Preview",
        ["本地试用"] = "Preview",
        ["切换界面语言"] = "Switch language",
        ["语言"] = "Language",
        ["界面语言"] = "Interface language",
        ["最小化"] = "Minimize",
        ["最大化或还原"] = "Maximize or restore",
        ["收起到托盘"] = "Minimize to tray",
        ["关闭"] = "Close",
        ["完成"] = "Done",

        // Live preview & playground
        ["实时预览"] = "Live preview",
        ["轻甩预览"] = "Light shake",
        ["快甩预览"] = "Fast shake",
        ["左键"] = "Left",
        ["中键"] = "Middle",
        ["右键"] = "Right",
        ["试试不同的指针"] = "Try different cursors",
        ["链接"] = "Link",
        ["禁止"] = "Block",
        ["缩放"] = "Resize",
        ["准星"] = "Cross",
        ["帮助"] = "Help",
        ["拖选这行文字，试试指针变化"] = "Select this text to preview the cursor transition",
        ["把鼠标移到上面的按钮，看看指针怎么变。"] = "Hover over the tiles above to test cursor transitions.",
        ["已触发禁止指针的轻微震动。"] = "Triggered the subtle forbidden-cursor shake.",
        ["左键动效已关闭。"] = "Left-click animation is off.",

        // Presets & appearance
        ["预设外观"] = "Presets",
        ["恢复预设"] = "Reset preset",
        ["仅恢复当前预设"] = "Reset only this preset",
        ["恢复当前预设"] = "Reset preset",
        ["V 形指针"] = "Chevron",
        ["切角箭头"] = "Cut Arrow",
        ["柔和圆点"] = "Soft Dot",
        ["Windows 经典"] = "Windows Classic",
        ["Windows 经典动态"] = "Windows Classic",
        ["大小与颜色"] = "Size & color",
        ["指针大小"] = "Cursor size",
        ["默认大小"] = "Default size",
        ["默认指针大小"] = "Default cursor size",
        ["只影响跟随默认大小的形态。已单独设置的大小保持不变。"] = "Applies only to shapes following the default size. Custom overrides stay unchanged.",
        ["主色"] = "Accent",
        ["描边色"] = "Outline",
        ["按键动效色"] = "Effect color",
        ["自定义主色"] = "Custom accent color",
        ["自定义描边色"] = "Custom outline color",
        ["自定义按键动效色"] = "Custom effect color",
        ["打开色谱，自定义主色"] = "Pick a custom accent color",
        ["打开色谱，自定义描边色"] = "Pick a custom outline color",
        ["打开色谱，自定义按键动效色"] = "Pick a custom effect color",
        ["链接指针样式"] = "Link cursor",
        ["链接样式"] = "Link cursor",
        ["极简圆环"] = "Minimal ring",
        ["灵动手型"] = "Animated hand",
        ["配色与描边"] = "Colors & outline",
        ["颜色反转、黑白模式、动效色"] = "Invert, monochrome & effect color",
        ["配色模式与黑白反转"] = "Color mode and monochrome presets",
        ["原色"] = "Original",
        ["颜色反转"] = "Invert",
        ["内外互换"] = "Swap",
        ["黑底白边"] = "Dark",
        ["白底黑边"] = "Light",
        ["使用当前预设保存的主色与描边色"] = "Use the accent and outline colors saved for this preset",
        ["主色和描边分别取 RGB 反色，保留透明度和按键动效色"] = "Invert RGB values for accent and outline while keeping opacity and effect color",
        ["交换主色和描边色"] = "Swap accent and outline colors",
        ["黑白反转 · 黑色指针，白色描边"] = "Monochrome · Black fill with white outline",
        ["黑白反转 · 白色指针，黑色描边"] = "Monochrome · White fill with black outline",
        ["描边粗细"] = "Outline width",
        ["调整轮廓线宽"] = "Adjust outline thickness",
        ["显示反色后的色值，透明度不变"] = "Showing inverted RGB values (opacity unchanged)",
        ["主色与描边已交换"] = "Accent and outline swapped",
        ["展开「配色与描边」选原色可继续调色"] = "Open Colors & outline and select Original to edit colors",
        ["每套预设单独保存"] = "Saved per preset",
        ["暖白"] = "Warm White",
        ["鼠尾草绿"] = "Sage Green",
        ["雾蓝"] = "Mist Blue",
        ["丁香紫"] = "Lilac",
        ["陶土红"] = "Terracotta",
        ["麦芽金"] = "Malt Gold",
        ["默认墨色"] = "Default Ink",
        ["纯黑"] = "Pure Black",
        ["松绿"] = "Pine Green",
        ["靛蓝"] = "Indigo",
        ["可可"] = "Cocoa",
        ["纯白"] = "Pure White",

        // Per-shape sizing
        ["按形态设置大小"] = "Size by shape",
        ["文字、链接、窗口缩放等"] = "Text, links, resize handles, and more",
        ["‹  返回外观"] = "‹  Back",
        ["全部跟随默认"] = "Reset all",
        ["只清除当前预设中各形态的独立大小"] = "Clear all custom shape sizes in this preset",
        ["选择一个形态，再拖动滑块。单独设置后，修改默认大小不会影响它。"] = "Select a shape and drag the slider. Custom sizes stay independent of the default size.",
        ["指针形态"] = "Cursor shape",
        ["跟随默认"] = "Use default",
        ["跟随"] = "Auto",
        ["每套预设单独保存。已安装静态主题时，可到「系统设置」更新该主题。"] = "Saved per preset. If you use a static cursor theme, update it under System.",
        ["常规指针"] = "Arrow",
        ["文本"] = "Text",
        ["移动"] = "Move",
        ["忙碌"] = "Busy",
        ["后台忙碌"] = "Working",
        ["备用选择"] = "Alt Select",
        ["垂直调整"] = "Resize ↕",
        ["水平调整"] = "Resize ↔",
        ["斜向 ↘"] = "Resize ↘",
        ["斜向 ↗"] = "Resize ↗",
        ["当前预设的所有形态已跟随默认大小"] = "All shapes in this preset now follow the default size",

        // Motion
        ["移动与回弹"] = "Motion & rebound",
        ["每套外观单独保存"] = "Saved per preset",
        ["跟随手感"] = "Follow feel",
        ["柔和"] = "Soft",
        ["均衡"] = "Balanced",
        ["灵敏"] = "Responsive",
        ["平滑跟随，适合缓慢移动"] = "Smooth trailing for slow movement",
        ["兼顾跟手和回弹"] = "Balances responsiveness and rebound",
        ["快速跟随，更贴近实际落点"] = "Tight tracking close to the actual cursor",
        ["想要更平滑就选柔和，想要更跟手就选灵敏。"] = "Choose Soft for smoother motion or Responsive for tighter tracking.",
        ["移动拉伸"] = "Motion stretch",
        ["设为 0 即可关闭拉伸"] = "Set to 0 to turn off stretch",
        ["快速移动时，指针尾部会拉长。设为 0 关闭拉伸。"] = "The cursor tail stretches during fast movement. Set to 0 to disable.",
        ["松开回弹"] = "Release bounce",
        ["左、中、右键松开后，指针像弹簧一样往复回弹。按下时形变越大，松开时回弹越明显。相同形变下，4 倍势能对应约 2 倍振幅。"] = "After releasing a mouse button, the cursor rebounds like a spring. Stronger press deformation creates a livelier rebound (4× energy ≈ 2× amplitude).",
        ["在左侧试按鼠标，松开后看看指针弹几下。设为 0 关闭回弹。"] = "Click the preview on the left to test the rebound. Set to 0 to disable.",
        ["速度微调"] = "Fine tuning",
        ["回正速度、形态过渡"] = "Recovery & shape morph speed",
        ["拉伸后回正"] = "Snap-back",
        ["调整指针甩动后回正的速度"] = "How quickly the cursor recovers after a flick",
        ["切换指针形态"] = "Shape morph",
        ["控制不同指针形态间切换的快慢"] = "How fast shapes morph into one another",
        ["数值越大，完成动作越快。把鼠标移到左侧的链接上试试。"] = "Higher values transition faster. Hover over the Link tile on the left to test.",
        ["刷新与性能"] = "Refresh & performance",
        ["轻量模式、刷新率上限"] = "Low-power mode & refresh cap",
        ["轻量模式与刷新率"] = "Power & refresh",
        ["轻量模式"] = "Low-power mode",
        ["轻量模式已开"] = "Low-power on",
        ["兼容模式"] = "Compatibility mode",
        ["刷新率"] = "Refresh rate",
        ["刷新率上限"] = "Max refresh rate",
        ["每秒最多刷新的次数"] = "Maximum frames rendered per second",
        ["Winlator 兼容模式已限帧，备用指针最高 30 帧。"] = "Winlator mode caps rendering; fallback cursor is capped at 30 FPS.",
        ["桌面和辅助显示最高 60 帧，备用指针最高 30 帧。所有预设通用。"] = "Caps desktop and helper rendering at 60 FPS and fallback cursor at 30 FPS. Shared across presets.",

        // Mouse & keyboard effects
        ["鼠标按键"] = "Mouse buttons",
        ["点击动效"] = "Click animations",
        ["左键、中键、右键"] = "Left, middle, right",
        ["左键动效"] = "Left button",
        ["中键动效"] = "Middle button",
        ["右键动效"] = "Right button",
        ["恢复默认动效"] = "Reset effects",
        ["仅恢复当前指针的三个按键动效"] = "Reset left, middle, and right animations for this preset",
        ["每套外观单独保存，可重复选用同一种动效。"] = "Saved per preset. You can reuse the same animation on multiple buttons.",
        ["左臂收短"] = "Shorten L",
        ["右臂收短"] = "Shorten R",
        ["左角收拢"] = "Tuck left",
        ["右角收拢"] = "Tuck right",
        ["两翼合拢"] = "Fold wings",
        ["顺时针偏转"] = "Tilt right",
        ["原色缩小"] = "Shrink",
        ["放大变色"] = "Grow & tint",
        ["缩小变色"] = "Shrink & tint",
        ["整体收缩"] = "Squeeze",
        ["箭头压缩"] = "Compress",
        ["无动效"] = "None",
        ["滚轮与键盘"] = "Wheel & keyboard",
        ["所有预设通用"] = "Shared across presets",
        ["滚轮拉扯"] = "Wheel stretch",
        ["随滚轮方向轻轻拉伸，停下后自然回弹。"] = "Gently stretches with scroll direction and rebounds when you stop.",
        ["键盘动效"] = "Keyboard effects",
        ["按键时在指针旁弹出键帽或字符。"] = "Pop up a keycap or glyph beside the cursor as you type.",
        ["显示真实按键"] = "Show actual keys",
        ["输入密码、验证码或共享屏幕前请关闭此项。"] = "Turn off before entering passwords, codes, or sharing your screen.",
        ["键盘动效样式"] = "Keyboard effect style",
        ["弹出键帽"] = "Keycaps",
        ["飞散字符"] = "Scattered glyphs",
        ["键帽大小"] = "Keycap size",
        ["字符大小"] = "Glyph size",
        ["键盘动效大小"] = "Keyboard effect size",
        ["长按方式"] = "Hold mode",
        ["键盘长按方式"] = "Keyboard hold mode",
        ["按住蓄力"] = "Hold to charge",
        ["连续冒出"] = "Auto-repeat",
        ["按住不放持续蓄力，松开后弹得更高或飞得更远"] = "Hold to charge up, then release for a higher jump or longer throw",
        ["按住不放时按设定频率连续弹出键帽或字符"] = "Continuously emit keycaps or glyphs at the chosen rate while held",
        ["连发频率"] = "Repeat rate",
        ["键盘连发频率"] = "Keyboard repeat rate",
        ["按住按键时每秒冒出的次数"] = "Emissions per second while holding a key",
        ["按住越久，键帽弹得越高"] = "Hold longer to jump higher",
        ["一次一枚，按住越久飞得越远"] = "One glyph per press, farther when held",
        ["使用空白键帽"] = "blank keycaps",
        ["使用随机符号"] = "random symbols",
        ["向上滚"] = "Scroll up",
        ["向下滚"] = "Scroll down",
        ["试敲一下"] = "Test key",
        ["仅在左侧演示"] = "Previews on the left",

        // Finder
        ["晃一晃，找到指针"] = "Shake to find your cursor",
        ["快速左右或上下晃动两次，画圈不会触发。"] = "Shake quickly side-to-side or up-and-down twice. Circles won't trigger it.",
        ["晃动放大指针"] = "Shake to enlarge",
        ["晃得越快，指针越大。停下后弹回原来的大小。"] = "Faster shakes enlarge it further, then it springs back when you stop.",
        ["放大上限"] = "Max zoom",
        ["保持时长"] = "Hold time",
        ["默认"] = "0.3s",
        ["1 秒"] = "1s",
        ["2 秒"] = "2s",
        ["3 秒"] = "3s",
        ["5 秒"] = "5s",
        ["移动后"] = "Move",
        ["停手后短暂保持约 0.3 秒随即弹回"] = "Holds briefly (0.3 s) after stopping, then springs back",
        ["停手后保持放大约 1 秒"] = "Stays enlarged for 1 second after stopping",
        ["停手后保持放大约 2 秒"] = "Stays enlarged for 2 seconds after stopping",
        ["停手后保持放大约 3 秒"] = "Stays enlarged for 3 seconds after stopping",
        ["停手后保持放大约 5 秒"] = "Stays enlarged for 5 seconds after stopping",
        ["保持放大，直到再次移动指针再缩小"] = "Stay enlarged until you move the cursor again",
        ["停手后短暂保持约 0.3 秒，随即自然弹回原大小。"] = "Holds briefly (0.3 s) after stopping, then springs back.",
        ["停手后持续保持放大，直到再次移动指针、点击或按键才缩回。"] = "Stays enlarged until you move the cursor again, click, or press a key.",
        ["果冻弹性"] = "Elasticity",
        ["尖端贴住落点，尾部随速度拉长。换向时压扁，停下时轻轻弹回。"] = "The tip stays pinned while the tail stretches with speed, squashes on turns, and rebounds at rest.",
        ["轻弹"] = "Subtle",
        ["Q 弹"] = "Springy",
        ["超弹"] = "Bouncy",
        ["拉扯幅度小，很快恢复"] = "Light stretch with quick recovery",
        ["明显拉伸，在折返时挤压回弹"] = "Noticeable stretch with squash and rebound on turns",
        ["拉伸更长，停下后多弹两下"] = "Longer stretch with extra rebounds at rest",
        ["轻微拉伸，停手后快速收住。"] = "Light stretch that settles quickly.",
        ["拉伸和回弹都很明显，适合日常使用。"] = "Lively stretch and rebound for everyday use.",
        ["尾部拉得更长，停手后多晃两下。"] = "Longer tail stretch with extra rebounds at rest.",
        ["持续晃动时冒星星"] = "Sparkles on sustained shake",
        ["连续晃动约 1.2 秒，小星星就会从指针周围冒出来。"] = "After about 1.2 seconds of continuous shaking, sparkles burst around the cursor.",
        ["单向移动、拖动和全屏时不会触发。点击或按键后，指针会快速缩回原大小。"] = "Won't trigger during steady movement, dragging, or fullscreen. Clicking or typing shrinks it back immediately.",

        // System, updates, static themes & UIAccess
        ["本版更新"] = "What's new",
        ["重看当前版本的更新说明"] = "View release notes for this version",
        ["检查更新"] = "Check updates",
        ["检查更新或安装新版"] = "Check for updates or install",
        ["检查 GitHub 上的最新正式版"] = "Check GitHub for the latest stable release",
        ["自动检查并安装正式版"] = "Auto-update stable releases",
        ["了解与下载"] = "View Beta",
        ["启动后及每隔 24 小时检查 GitHub。下载并校验后自动切换，保留原有预设，成功后显示本版更新。"] = "Checks GitHub on startup and every 24 hours. Downloads, verifies, and updates automatically while keeping your presets.",
        ["登录 Windows 后自动启动"] = "Start with Windows",
        ["试用版保留原有开机启动设置"] = "Preview keeps your existing startup setting",
        ["显示托盘图标"] = "Show tray icon",
        ["关闭后 MorphCursor 仍会在后台运行。再次启动程序可以重新打开设置。"] = "MorphCursor keeps running in the background. Launch it again anytime to reopen Settings.",
        ["全屏游戏与视频时自动避让"] = "Yield in fullscreen games & video",
        ["全屏自动避让（兼容模式下暂不生效）"] = "Yield in fullscreen (unavailable in compatibility mode)",
        ["暂停动画，使用当前主题的静态指针。退出后使用 Windows 当前的指针方案。"] = "Pauses animation and switches to a static themed cursor. Restores Windows' scheme on exit.",
        ["截图与录屏时隐藏指针"] = "Hide cursor in screenshots & recordings",
        ["开启后，PixPin、Snipaste、系统截图和录屏等工具不会把动态指针和键帽动效截进去（需 Windows 10 2004 及以上）。录屏需要展示指针时关闭即可。"] = "Excludes the animated cursor and key effects from PixPin, Snipaste, Snipping Tool, and screen recorders (Windows 10 2004+). Turn off when recording cursor demos.",
        ["系统指针主题"] = "System cursor theme",
        ["退出后也保留外观，支持还原"] = "Persists after exit · Reversible",
        ["已安装 · 更新或还原"] = "Installed · Update or restore",
        ["已有备份 · 可还原"] = "Backup found · Reversible",
        ["安装当前主题"] = "Install theme",
        ["更新当前主题"] = "Update theme",
        ["还原 Windows 指针"] = "Restore defaults",
        ["将当前预设、配色和大小生成 15 个静态指针。更新时仍保留首次安装前的备份。"] = "Generates 15 static cursors from your current preset, colors, and size while preserving your pre-install backup.",
        ["还原首次安装前的 Windows 指针方案。"] = "Restore the Windows cursor scheme from before first installation.",
        ["已安装静态指针，退出后仍生效。更换配色或大小后，可点下方按钮更新。"] = "Static cursors are installed and persist after exit. Click below to update after changing colors or size.",
        ["检测到备份，Windows 指针与安装时不同。可还原安装前的方案。"] = "A backup was found, though current Windows cursors differ. You can restore your original scheme.",
        ["将当前主题保存为 Windows 静态指针，退出后仍生效。可随时还原安装前的方案。"] = "Save this theme as Windows static cursors that stay active after exit. Reversible anytime.",
        ["已还原安装前的 Windows 指针。"] = "Restored your pre-install Windows cursors.",
        ["已安装静态指针，退出 MorphCursor 后仍生效。"] = "Static cursors installed and remain active after exit.",
        ["操作未完成。请检查备份与目录权限，重启后再试。"] = "Operation failed. Check backup and folder permissions, then try again.",
        ["正在处理其他操作，请稍后重试。"] = "Another operation is in progress. Please try again shortly.",
        ["开始菜单与任务栏"] = "Start menu & taskbar",
        ["备用指针、UIAccess 辅助显示"] = "Fallback cursor & UIAccess",
        ["已选择 UIAccess · 查看状态"] = "UIAccess enabled · View status",
        ["隐藏 Windows 原生指针"] = "Hide native Windows cursor",
        ["系统界面使用备用指针"] = "Use fallback cursor on system UI",
        ["开始菜单、任务栏、Alt+Tab、Win+G、输入法切换菜单及可识别的候选框使用同主题的备用指针。箭头和链接指针支持摇晃放大，尺寸受系统指针画布限制。"] = "Uses a matching fallback cursor on Start, taskbar, Alt+Tab, Game Bar, and IME menus. Arrow and link cursors support shake zoom within system canvas limits.",
        ["备用指针保留弹性和按键动效"] = "Animate fallback cursor",
        ["系统菜单和普通管理员窗口中的箭头、链接和后台忙碌指针可使用原生动效。关闭后保留静态备用指针。"] = "Enables native animations for arrow, link, and busy cursors in system menus and elevated windows. Turn off for a static fallback.",
        ["优先使用 UIAccess 辅助显示"] = "Use UIAccess overlay",
        ["安装并启用 UIAccess"] = "Install & enable UIAccess",
        ["在系统界面优先使用受信任的指针显示组件，遮挡或断开时自动切回备用指针。"] = "Uses the trusted display helper over system UI and falls back automatically if blocked or disconnected.",
        ["首次需管理员确认。将安装指针组件，并在本机受信任的根证书库添加自签名代码签名证书，影响所有用户。"] = "Requires administrator approval once. Installs the display helper and adds a self-signed code-signing certificate to the local machine's trusted root store.",
        ["关闭开关仅停用辅助显示。卸载会同时移除本机签名证书。"] = "Turning this off disables the helper only. Uninstalling also removes the local signing certificate.",
        ["需隐藏原生指针并启用备用指针。仅显示指针，不接管输入。"] = "Requires hiding the native cursor and enabling the fallback cursor. Renders the cursor only without capturing input.",
        ["辅助显示尚未生效。请开启「隐藏 Windows 原生指针」和「系统界面使用备用指针」。"] = "Not active yet. Enable “Hide native Windows cursor” and “Use fallback cursor on system UI”.",
        ["开始安装"] = "Install",
        ["重新检测"] = "Recheck",
        ["卸载组件和证书"] = "Uninstall helper & cert",
        ["应用排除与兼容"] = "Exclusions & compatibility",
        ["指定程序、Winlator"] = "App exclusions & Winlator",
        ["应用排除"] = "App exclusions",
        ["应用排除 · 交还系统指针"] = "App exclusions · Restore system cursor",
        ["自动避让小黄鸭和 Magpie 的缩放画面。其他程序可填进程名，用逗号分隔。"] = "Automatically yields to Lossless Scaling and Magpie. Add other process names separated by commas.",
        ["Winlator 兼容模式"] = "Winlator compatibility mode",
        ["Winlator 兼容模式 · 实验性"] = "Winlator compatibility · Experimental",
        ["使用虚拟桌面坐标，最高 60 帧，暂停普通全屏避让。"] = "Uses virtual desktop coordinates, caps at 60 FPS, and disables standard fullscreen yielding.",
        ["高级设置"] = "Advanced",
        ["点击校准、性能信息、配置文件"] = "Click snap, diagnostics & config files",
        ["点击时对齐实际落点"] = "Snap to click point",
        ["显示性能信息"] = "Show performance overlay",
        ["配置文件"] = "Configuration files",
        ["当前配置"] = "Current configuration",

        // Statistics
        ["键盘统计"] = "Keyboard",
        ["鼠标统计"] = "Mouse",
        ["统计设备"] = "Statistics device",
        ["统计范围"] = "Time range",
        ["开启统计"] = "Enable stats",
        ["统计已开启"] = "Stats on",
        ["开启按键统计"] = "Enable key statistics",
        ["开启键盘统计"] = "Enable keyboard statistics",
        ["开启鼠标统计"] = "Enable mouse statistics",
        ["今日"] = "Today",
        ["累计"] = "All time",
        ["今日按键次数"] = "Keys today",
        ["累计按键次数"] = "Total keys",
        ["今日用过的键数"] = "Unique keys today",
        ["点击次数"] = "Clicks",
        ["滚动格数"] = "Scroll steps",
        ["指针移动（像素）"] = "Cursor travel (px)",
        ["桌面移动（估算）"] = "Desk travel (est.)",
        ["常用按键"] = "Top keys",
        ["按键热力图"] = "Key heatmap",
        ["少"] = "Less",
        ["多"] = "More",
        ["查看全部"] = "View all",
        ["收起"] = "Collapse",
        ["清空统计"] = "Clear stats",
        ["清空键盘统计"] = "Clear keyboard stats",
        ["清空鼠标统计"] = "Clear mouse stats",
        ["滚轮方向"] = "Scroll direction",
        ["侧键 X1"] = "Side X1",
        ["侧键 X2"] = "Side X2",
        ["统计默认关闭，开启后开始计数。"] = "Off by default. Turn on to start counting.",
        ["开启统计后试着按几个键"] = "Enable stats and press a few keys",
        ["按下第一个键，看看排行"] = "Press any key to start the ranking",
        ["悬停查看单键次数，功能键和小键盘也计入统计。"] = "Hover a key for counts. Function keys and numpad are included.",
        ["次数仅保存在本机，不保存输入内容或按键顺序。"] = "Stored locally only. Typed text and key order are never recorded.",
        ["统计仅保存在本机，不保存点击位置或移动轨迹。"] = "Stored locally only. Click positions and cursor paths are never recorded.",
        ["长按只算一次。暂停动画、进入避让或安全界面时暂停统计。"] = "Held keys count once. Pauses when animation is paused, yielded, or on secure surfaces.",
        ["统计按键、滚轮和移动距离。暂停动画、进入避让或安全界面时暂停统计。"] = "Tracks clicks, wheel steps, and travel. Pauses when animation is paused, yielded, or on secure surfaces.",
        ["只保存每个按键的次数。部分网页密码框无法自动识别，输入敏感信息前可关闭统计。"] = "Stores aggregate key counts only. Some web password fields aren't detectable—turn off before entering secrets.",
        ["部分密码框无法识别，输入敏感信息前请关闭统计。"] = "Some password fields can't be detected. Turn off before entering sensitive info.",
        ["键盘统计未开启"] = "Keyboard stats are off",
        ["鼠标统计未开启"] = "Mouse stats are off",
        ["开启后可查看每天按了多少次键、哪些键最常用，以及按键热力图。"] = "Track daily key presses, top keys, and your keyboard heatmap.",
        ["开启后可查看鼠标各键的点击次数、滚轮方向和移动距离。"] = "Track mouse clicks, scroll direction, and cursor travel distance.",
        ["只想统计鼠标时，单独打开右上角的开关即可。"] = "You can enable mouse stats on its own using the switch in the top right.",
        ["未开启统计 · 已有次数保留在本机"] = "Stats off · Existing counts stay on this PC",
        ["当前已暂停，返回普通桌面后继续"] = "Paused · Resumes on the regular desktop",
        ["统计中 · 自首次开启或上次清空起累计"] = "Counting · Since first enabled or last reset",
        ["屏幕按像素累计，桌面距离根据鼠标当前 DPI 估算。"] = "Screen distance is measured in pixels; desk distance is estimated from mouse DPI.",
        ["桌面距离按备用 DPI 估算，调整后只影响后续移动。"] = "Desk distance uses fallback DPI. Changes apply to future movement only.",
        ["移动鼠标可自动识别 G502 HERO。其他鼠标可填写备用 DPI。"] = "Move a G502 HERO for auto DPI detection, or enter a fallback DPI for other mice.",
        ["开启后统计指针路程。识别到鼠标 DPI 时还会估算桌面距离。"] = "Tracks cursor distance when enabled, plus estimated desk travel when DPI is known.",
        ["备用 DPI"] = "Fallback DPI",
        ["备用鼠标 DPI"] = "Fallback mouse DPI",
        ["无法自动读取时，填写鼠标驱动里的 DPI，按回车保存。留空可停用桌面估算。"] = "Enter the DPI from your mouse software and press Enter. Leave blank to disable desk distance.",
        ["按屏幕上连续采样的指针位置计算。快速转弯时可能略低于实际路程。"] = "Measured from sampled screen positions. Sharp turns may read slightly low.",
        ["用鼠标的相对位移和当时的 DPI 估算。缺少 DPI 的时段只累计屏幕像素。"] = "Estimated from raw mouse motion and active DPI. Periods without DPI count screen pixels only.",
        ["统计文件读取失败，统计已关闭"] = "Could not load statistics file; tracking was turned off",
        ["统计保存失败，重启后可能恢复旧设置"] = "Could not save statistics; previous counts may return after restart",
        ["自动"] = "Auto",
        ["小键盘"] = "Numpad",
        ["左"] = "Left",
        ["右"] = "Right",
        ["按键"] = "Key",
        ["截屏"] = "Print Screen",
        ["退格"] = "Backspace",
        ["空格"] = "Space",
        ["菜单"] = "Menu",
        ["↑  向上"] = "↑  Up",
        ["↓  向下"] = "↓  Down",
        ["←  向左"] = "←  Left",
        ["→  向右"] = "→  Right",
        ["千米"] = "km",
        ["米"] = "m",
        ["厘米"] = "cm",
        ["键盘"] = "Keyboard",
        ["鼠标"] = "Mouse",

        // Footer, dialogs & status messages
        ["导入主题"] = "Import theme",
        ["导出主题"] = "Export theme",
        ["导入 MorphCursor 主题"] = "Import MorphCursor theme",
        ["导出 MorphCursor 主题"] = "Export MorphCursor theme",
        ["导入失败"] = "Import failed",
        ["导出失败"] = "Export failed",
        ["自动保存已开启"] = "Auto-save is on",
        ["快捷键不可用，请从托盘切换"] = "Hotkey unavailable · Use tray menu",
        ["已保存"] = "Saved",
        ["界面语言已保存"] = "Language saved",
        ["已恢复当前指针的默认按键动效。"] = "Restored default click animations for this preset.",
        ["寻找指针设置已保存 · 所有预设通用"] = "Finder settings saved · Shared across presets",
        ["已应用预设并自动保存。"] = "Preset applied and saved.",
        ["链接反馈已切换为“灵动手型”。"] = "Link cursor switched to Animated hand.",
        ["链接反馈已切换为“极简圆环”。"] = "Link cursor switched to Minimal ring.",
        ["键盘动效已保存"] = "Keyboard effects saved",
        ["跟随手感已保存到当前预设"] = "Follow feel saved to this preset",
        ["已保存真实按键显示，输入敏感信息前请关闭"] = "Actual keys enabled — turn off before entering sensitive info",
        ["已切换为空白键帽"] = "Switched to blank keycaps",
        ["已切换为随机符号"] = "Switched to random symbols",
        ["修改已应用 · 自动保存"] = "Changes saved",
        ["已切换配色 · 按键动效色保持不变"] = "Color mode updated · Effect color kept",
        ["颜色已应用并自动保存。"] = "Colors saved.",
        ["颜色格式应为 #RRGGBB 或 #AARRGGBB。"] = "Colors must use #RRGGBB or #AARRGGBB format.",
        ["主色和描边不能同时完全透明。"] = "Accent and outline cannot both be fully transparent.",
        ["开机启动设置未更改。"] = "Startup setting unchanged.",
        ["已启用开机启动并自动保存。"] = "Start with Windows enabled.",
        ["已关闭开机启动并自动保存。"] = "Start with Windows disabled.",
        ["当前预设已恢复出厂参数并自动保存。"] = "Preset reset to factory defaults.",

        // Tray menu & notifications
        ["打开设置…"] = "Open Settings…",
        ["暂停指针动画  (Ctrl+Alt+M)"] = "Pause cursor animation  (Ctrl+Alt+M)",
        ["继续指针动画  (Ctrl+Alt+M)"] = "Resume cursor animation  (Ctrl+Alt+M)",
        ["切换预设"] = "Presets",
        ["更多选项"] = "More options",
        ["检查更新…"] = "Check for updates…",
        ["退出"] = "Exit",
        ["指针动画已启用。按 Ctrl+Alt+M 可暂停动画。"] = "Cursor animation enabled. Press Ctrl+Alt+M to pause.",
        ["动画已暂停。按 Ctrl+Alt+M 继续，退出程序可还原 Windows 指针。"] = "Animation paused. Press Ctrl+Alt+M to resume, or exit to restore Windows cursors.",

        // Release notes & updates
        ["在浏览器中打开 GitHub 发布页"] = "Open the GitHub release page in your browser",
        ["完整发布说明  ↗"] = "Full release notes  ↗",
        ["知道了"] = "Got it",
        ["请打开完整发布说明查看本次改动。"] = "Open the full release notes to see what changed.",
        ["切换中"] = "Switching",
        ["取消"] = "Cancel",
        ["立即更新"] = "Update now",
        ["未找到有效的正式版。"] = "No valid stable release was found.",
        ["正式版缺少 Windows x64 压缩包。"] = "The release is missing the Windows x64 ZIP package.",
        ["安装包大小或 GitHub 校验信息无效。"] = "Invalid package size or GitHub checksum.",
        ["安装包来源与仓库不符。"] = "Package download URL does not match the repository.",
        ["下载地址不属于 GitHub。"] = "Download URL is not hosted on GitHub.",
        ["下载请求失败。"] = "Download request failed.",
        ["下载重定向次数过多。"] = "Too many download redirects.",
        ["下载的安装包超过预期大小。"] = "Downloaded package exceeded the expected size.",
        ["安装包校验失败，已保留当前版本。"] = "Package verification failed. Kept the current version.",
        ["压缩包中未找到唯一的 MorphCursor 主程序。"] = "Could not find a unique MorphCursor executable in the archive.",
        ["主程序解压长度异常。"] = "Unexpected extracted executable size.",
        ["主程序不完整。"] = "Extracted executable is incomplete.",
        ["主程序版本与发布标签不一致。"] = "Executable version does not match the release tag.",
        ["设置未保存，已停止更新。"] = "Settings could not be saved; update stopped.",

        // UIAccess status & app error dialogs
        ["UIAccess 已就绪。遇到遮挡时自动使用备用指针。"] = "UIAccess is ready. Falls back automatically when occluded.",
        ["已关闭。系统界面沿用原有备用指针设置。"] = "Off. System UI uses your fallback cursor setting.",
        ["已切回备用指针。"] = "Switched back to the fallback cursor.",
        ["无法保存开关，请检查配置目录的写入权限。"] = "Could not save this setting. Check write permissions for the config folder.",
        ["请先开启「隐藏 Windows 原生指针」和「系统界面使用备用指针」。"] = "Enable “Hide native Windows cursor” and “Use fallback cursor on system UI” first.",
        ["上次安装未完成，请先卸载组件和证书。"] = "Previous setup didn't finish. Uninstall the helper and certificate first.",
        ["请等待当前操作完成后再试。"] = "Wait for the current operation to finish and try again.",
        ["请使用完整的 MorphCursor.exe 运行安装。"] = "Run setup from the full MorphCursor.exe package.",
        ["正在等待管理员确认卸载…"] = "Waiting for administrator approval to uninstall…",
        ["正在等待管理员确认安装和证书信任…"] = "Waiting for administrator approval to install and trust the certificate…",
        ["已取消，继续使用原有备用指针。"] = "Cancelled. Continuing with the fallback cursor.",
        ["操作未完成，继续使用原有备用指针。"] = "Setup did not finish. Continuing with the fallback cursor.",
        ["已卸载组件和本机签名证书。"] = "Uninstalled the helper component and local signing certificate.",
        ["安装完成，正在检测权限…"] = "Installed. Verifying permissions…",
        ["已取消管理员授权，继续使用原有备用指针。"] = "Administrator prompt cancelled. Continuing with the fallback cursor.",
        ["无法启动安装程序，继续使用原有备用指针。"] = "Could not launch setup. Continuing with the fallback cursor.",
        ["正在重新检测组件…"] = "Rechecking component…",
        ["正在等待 Windows 确认 UIAccess 权限…"] = "Waiting for Windows to verify UIAccess…",
        ["未安装已签名组件。"] = "Signed helper component is not installed.",
        ["无法连接指针显示组件。"] = "Could not connect to the cursor display helper.",
        ["当前使用备用指针。"] = "Using the fallback cursor.",
        ["UIAccess 组件已退出，已恢复原有设置。"] = "UIAccess helper exited. Restored fallback behavior.",
        ["组件未响应或未获得 UIAccess，已恢复原有设置。"] = "Helper did not respond or lacks UIAccess. Restored fallback behavior.",
        ["无法验证 UIAccess 窗口，已恢复原有设置。"] = "Could not verify the UIAccess window. Restored fallback behavior.",
        ["组件连接已中断，已恢复原有设置。"] = "Lost connection to the helper. Restored fallback behavior.",
        ["辅助显示暂时受阻，已启用备用指针，将自动重试。"] = "Helper temporarily occluded. Fallback cursor is active and will retry.",
        ["动效绘制失败，已恢复原有设置。"] = "Overlay rendering failed. Restored fallback behavior.",
        ["无法启动指针恢复保护。请检查权限或重启 MorphCursor。"] = "Could not start cursor recovery protection. Check permissions or restart MorphCursor.",
        ["开机启动设置失败"] = "Startup setting failed",
        ["MorphCursor 安全恢复"] = "MorphCursor Safe Recovery",
        ["MorphCursor 无法安全切换指针，已停止动画并尝试恢复 Windows 指针。\n\n你仍可以从托盘打开设置或退出程序。"] = "MorphCursor could not safely switch cursors. Animation was paused and Windows cursors were restored.\n\nYou can still open Settings or exit from the tray."
    };

    private static readonly HashSet<string> EnglishValues =
        English.Values.ToHashSet(StringComparer.Ordinal);

    internal static string Text(string value, UiLanguage language) =>
        language == UiLanguage.English && English.TryGetValue(value, out var translated)
            ? translated : value;

    internal static string Text(string value) => Text(value, Current);

    internal static void Apply(DependencyObject root, UiLanguage language)
    {
        foreach (var element in Enumerate(root, new HashSet<DependencyObject>()))
        {
            var original = Originals.GetOrCreateValue(element);
            ApplyText(element, original, language);
        }
    }

    private static IEnumerable<DependencyObject> Enumerate(DependencyObject root, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(root) || GetIgnore(root)) yield break;
        yield return root;
        if (root is Visual or System.Windows.Media.Media3D.Visual3D)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
                foreach (var item in Enumerate(VisualTreeHelper.GetChild(root, i), visited))
                    yield return item;
        }
        foreach (var item in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach (var child in Enumerate(item, visited))
                yield return child;
    }

    private static void ApplyText(DependencyObject element, OriginalValues saved, UiLanguage language)
    {
        if (element is TextBlock text) saved.Text = Replace(text.Text, saved.Text, v => text.Text = v, language);
        if (element is ContentControl content && content.Content is string contentValue)
            saved.Content = Replace(contentValue, saved.Content, v => content.Content = v, language);
        if (element is HeaderedContentControl header && header.Header is string headerValue)
            saved.Header = Replace(headerValue, saved.Header, v => header.Header = v, language);
        if (element is Expander expander && expander.Tag is string tagValue)
            saved.Tag = Replace(tagValue, saved.Tag, v => expander.Tag = v, language);
        if (element is FrameworkElement framework && framework.ToolTip is string toolTipValue)
            saved.ToolTip = Replace(toolTipValue, saved.ToolTip, v => framework.ToolTip = v, language);
        var automation = AutomationProperties.GetName(element);
        if (!string.IsNullOrEmpty(automation))
            saved.AutomationName = Replace(automation, saved.AutomationName,
                v => AutomationProperties.SetName(element, v), language);
    }

    private static string Replace(string value, string? saved, Action<string> set, UiLanguage language)
    {
        var source = saved != null && EnglishValues.Contains(value) ? saved : value;
        if (saved == null || (!EnglishValues.Contains(value) && !string.Equals(saved, value, StringComparison.Ordinal)))
            saved = source;
        var output = Text(source, language);
        if (!string.Equals(value, output, StringComparison.Ordinal)) set(output);
        return source;
    }
}

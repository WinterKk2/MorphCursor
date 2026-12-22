using System.Drawing;
using System.Windows.Forms;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

internal sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _appIcon;
    private readonly ToolStripMenuItem _minimalItem;
    private readonly ToolStripMenuItem _neonItem;
    private readonly ToolStripMenuItem _dotItem;
    private readonly ToolStripMenuItem _windowsItem;
    private readonly ToolStripMenuItem _linkCircleItem;
    private readonly ToolStripMenuItem _linkHandItem;
    private readonly ToolStripMenuItem _shellFallbackItem;
    private readonly ToolStripMenuItem _fullscreenPauseItem;
    private readonly ToolStripMenuItem _diagnosticsItem;
    private readonly ToolStripMenuItem _toggleItem;
    private bool _isSynchronizing;

    public TrayIconService(
        Action openSettings,
        Action toggleCursorMode,
        bool initialCursorModeActive,
        Action<CursorPreset> setPreset,
        CursorPreset initialPreset,
        Action<LinkCursorStyle> setLinkStyle,
        LinkCursorStyle initialLinkStyle,
        Action<bool> setShellFallback,
        bool initialShellFallback,
        Action<bool> setFullscreenPause,
        bool initialFullscreenPause,
        Action<bool> setDiagnostics,
        bool initialDiagnostics,
        Action exitApplication)
    {
        var menu = new ContextMenuStrip();
        var settingsItem = new ToolStripMenuItem("打开设置…")
        {
            Font = new Font(
                SystemFonts.MenuFont ?? SystemFonts.DefaultFont,
                FontStyle.Bold)
        };
        settingsItem.Click += (_, _) => openSettings();

        _toggleItem = new ToolStripMenuItem(
            initialCursorModeActive
                ? "暂停自定义指针  (Ctrl+Alt+M)"
                : "启用自定义指针  (Ctrl+Alt+M)");
        _toggleItem.Click += (_, _) =>
        {
            toggleCursorMode();
        };

        var presetItem = new ToolStripMenuItem("预设");
        var minimalItem = CreatePresetItem(
            "V 形指针",
            CursorPreset.VibeMinimal);
        var neonItem = CreatePresetItem(
            "切角箭头",
            CursorPreset.NeonTrail);
        var dotItem = CreatePresetItem(
            "柔和圆点",
            CursorPreset.SoftDot);
        var windowsItem = CreatePresetItem(
            "Windows 经典动态",
            CursorPreset.WindowsClassic);
        _minimalItem = minimalItem.MenuItem;
        _neonItem = neonItem.MenuItem;
        _dotItem = dotItem.MenuItem;
        _windowsItem = windowsItem.MenuItem;
        var presetItems = new[]
        {
            minimalItem,
            neonItem,
            dotItem,
            windowsItem
        };
        foreach (var item in presetItems)
        {
            item.MenuItem.Checked = item.Preset == initialPreset;
            item.MenuItem.Click += (_, _) =>
            {
                foreach (var candidate in presetItems)
                {
                    candidate.MenuItem.Checked =
                        ReferenceEquals(candidate.MenuItem, item.MenuItem);
                }

                setPreset(item.Preset);
            };
            presetItem.DropDownItems.Add(item.MenuItem);
        }

        var linkStyleItem = new ToolStripMenuItem("链接样式");
        _linkCircleItem = new ToolStripMenuItem("极简圆环")
        {
            Checked = initialLinkStyle == LinkCursorStyle.Circle
        };
        _linkHandItem = new ToolStripMenuItem("灵动手型")
        {
            Checked = initialLinkStyle == LinkCursorStyle.Hand
        };
        _linkCircleItem.Click += (_, _) =>
        {
            _linkCircleItem.Checked = true;
            _linkHandItem.Checked = false;
            setLinkStyle(LinkCursorStyle.Circle);
        };
        _linkHandItem.Click += (_, _) =>
        {
            _linkCircleItem.Checked = false;
            _linkHandItem.Checked = true;
            setLinkStyle(LinkCursorStyle.Hand);
        };
        linkStyleItem.DropDownItems.Add(_linkCircleItem);
        linkStyleItem.DropDownItems.Add(_linkHandItem);

        _shellFallbackItem = new ToolStripMenuItem(
            "开始菜单与任务栏系统备用指针")
        {
            Checked = initialShellFallback,
            CheckOnClick = true
        };
        _shellFallbackItem.CheckedChanged += (_, _) =>
        {
            if (!_isSynchronizing)
            {
                setShellFallback(_shellFallbackItem.Checked);
            }
        };

        _fullscreenPauseItem = new ToolStripMenuItem(
            "全屏游戏与视频时自动避让")
        {
            Checked = initialFullscreenPause,
            CheckOnClick = true
        };
        _fullscreenPauseItem.CheckedChanged += (_, _) =>
        {
            if (!_isSynchronizing)
            {
                setFullscreenPause(_fullscreenPauseItem.Checked);
            }
        };

        _diagnosticsItem = new ToolStripMenuItem("显示性能信息")
        {
            Checked = initialDiagnostics,
            CheckOnClick = true
        };
        _diagnosticsItem.CheckedChanged += (_, _) =>
        {
            if (!_isSynchronizing)
            {
                setDiagnostics(_diagnosticsItem.Checked);
            }
        };

        var exitItem = new ToolStripMenuItem("退出");
        exitItem.Click += (_, _) => exitApplication();
        menu.Items.Add(settingsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_toggleItem);
        menu.Items.Add(presetItem);
        menu.Items.Add(linkStyleItem);
        menu.Items.Add(_shellFallbackItem);
        menu.Items.Add(_fullscreenPauseItem);
        menu.Items.Add(_diagnosticsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _appIcon = LoadAppIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "MorphCursor",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => openSettings();
    }

    public void UpdateCursorMode(bool active, bool showNotification)
    {
        _toggleItem.Text = active
            ? "暂停自定义指针  (Ctrl+Alt+M)"
            : "启用自定义指针  (Ctrl+Alt+M)";
        if (!showNotification)
        {
            return;
        }

        _notifyIcon.BalloonTipTitle = "MorphCursor";
        _notifyIcon.BalloonTipText = active
            ? "自定义指针已启用。再次按 Ctrl+Alt+M 可恢复系统指针。"
            : "已恢复 Windows 系统指针。按 Ctrl+Alt+M 可重新启用。";
        _notifyIcon.BalloonTipIcon = ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(1200);
    }

    public void UpdateSettings(CursorSettings settings)
    {
        _isSynchronizing = true;
        try
        {
            _minimalItem.Checked =
                settings.Preset == CursorPreset.VibeMinimal;
            _neonItem.Checked =
                settings.Preset == CursorPreset.NeonTrail;
            _dotItem.Checked =
                settings.Preset == CursorPreset.SoftDot;
            _windowsItem.Checked =
                settings.Preset == CursorPreset.WindowsClassic;
            _linkCircleItem.Checked =
                settings.LinkStyle == LinkCursorStyle.Circle;
            _linkHandItem.Checked =
                settings.LinkStyle == LinkCursorStyle.Hand;
            _shellFallbackItem.Checked =
                settings.ShellCursorFallback;
            _fullscreenPauseItem.Checked =
                settings.PauseInFullscreen;
            _diagnosticsItem.Checked =
                settings.ShowDiagnostics;
        }
        finally
        {
            _isSynchronizing = false;
        }
    }

    private static PresetMenuItem CreatePresetItem(
        string label,
        CursorPreset preset) =>
        new(new ToolStripMenuItem(label), preset);

    private static Icon LoadAppIcon()
    {
        var resource = System.Windows.Application.GetResourceStream(
            new Uri(
                "pack://application:,,,/Assets/MorphCursor.ico",
                UriKind.Absolute));
        if (resource?.Stream is null)
        {
            return (Icon)SystemIcons.Application.Clone();
        }

        using (resource.Stream)
        using (var source = new Icon(resource.Stream))
        {
            return (Icon)source.Clone();
        }
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _appIcon.Dispose();
    }

    private readonly record struct PresetMenuItem(
        ToolStripMenuItem MenuItem,
        CursorPreset Preset);
}

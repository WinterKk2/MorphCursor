using System.Drawing;
using System.Windows.Forms;
using MorphCursor.App;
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
    private readonly ToolStripMenuItem _settingsItem;
    private readonly ToolStripMenuItem _presetItem;
    private readonly ToolStripMenuItem _linkStyleItem;
    private readonly ToolStripMenuItem _exitItem;
    private readonly ToolStripMenuItem _moreItem;
    private readonly ToolStripMenuItem _checkUpdatesItem;
    private bool _cursorModeActive;
    private bool _isSynchronizing;

    public TrayIconService(
        Action openSettings,
        Action checkUpdates,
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
        bool initialShowTrayIcon,
        Action exitApplication)
    {
        var menu = new ContextMenuStrip();
        _settingsItem = new ToolStripMenuItem(L("打开设置…"))
        {
            Font = new Font(
                SystemFonts.MenuFont ?? SystemFonts.DefaultFont,
                FontStyle.Bold)
        };
        _settingsItem.Click += (_, _) => openSettings();

        _cursorModeActive = initialCursorModeActive;
        _toggleItem = new ToolStripMenuItem(
            initialCursorModeActive
                ? L("暂停指针动画  (Ctrl+Alt+M)")
                : L("继续指针动画  (Ctrl+Alt+M)"));
        _toggleItem.Click += (_, _) =>
        {
            toggleCursorMode();
        };

        _presetItem = new ToolStripMenuItem(L("切换预设"));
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
            _presetItem.DropDownItems.Add(item.MenuItem);
        }

        _linkStyleItem = new ToolStripMenuItem(L("链接样式"));
        _linkCircleItem = new ToolStripMenuItem(L("极简圆环"))
        {
            Checked = initialLinkStyle == LinkCursorStyle.Circle
        };
        _linkHandItem = new ToolStripMenuItem(L("灵动手型"))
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
        _linkStyleItem.DropDownItems.Add(_linkCircleItem);
        _linkStyleItem.DropDownItems.Add(_linkHandItem);

        _shellFallbackItem = new ToolStripMenuItem(
            L("系统界面使用备用指针"))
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
            L("全屏游戏与视频时自动避让"))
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

        _diagnosticsItem = new ToolStripMenuItem(L("显示性能信息"))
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

        _exitItem = new ToolStripMenuItem(L("退出"));
        _exitItem.Click += (_, _) => exitApplication();
        _moreItem = new ToolStripMenuItem(L("更多选项"));
        _moreItem.DropDownItems.Add(_linkStyleItem);
        _moreItem.DropDownItems.Add(_fullscreenPauseItem);
        _moreItem.DropDownItems.Add(_shellFallbackItem);
        _moreItem.DropDownItems.Add(_diagnosticsItem);
        _moreItem.DropDownItems.Add(new ToolStripSeparator());
        _checkUpdatesItem = new ToolStripMenuItem(L("检查更新…"));
        _checkUpdatesItem.Click += (_, _) => checkUpdates();
        _moreItem.DropDownItems.Add(_checkUpdatesItem);

        menu.Items.Add(_settingsItem);
        menu.Items.Add(_toggleItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_presetItem);
        menu.Items.Add(_moreItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _appIcon = LoadAppIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _appIcon,
            Text = "MorphCursor",
            ContextMenuStrip = menu,
            Visible = initialShowTrayIcon
        };
        _notifyIcon.DoubleClick += (_, _) => openSettings();
    }

    public void UpdateCursorMode(bool active, bool showNotification)
    {
        _cursorModeActive = active;
        _toggleItem.Text = active
            ? L("暂停指针动画  (Ctrl+Alt+M)")
            : L("继续指针动画  (Ctrl+Alt+M)");
        if (!showNotification)
        {
            return;
        }

        _notifyIcon.BalloonTipTitle = "MorphCursor";
        _notifyIcon.BalloonTipText = active
            ? L("指针动画已启用。按 Ctrl+Alt+M 可暂停动画。")
            : L("动画已暂停。按 Ctrl+Alt+M 继续，退出程序可还原 Windows 指针。");
        _notifyIcon.BalloonTipIcon = ToolTipIcon.Info;
        _notifyIcon.ShowBalloonTip(1200);
    }

    public void UpdateSettings(CursorSettings settings)
    {
        Localization.Current = settings.Language;
        _settingsItem.Text = L("打开设置…");
        _toggleItem.Text = _cursorModeActive
            ? L("暂停指针动画  (Ctrl+Alt+M)")
            : L("继续指针动画  (Ctrl+Alt+M)");
        _presetItem.Text = L("切换预设");
        _minimalItem.Text = L("V 形指针");
        _neonItem.Text = L("切角箭头");
        _dotItem.Text = L("柔和圆点");
        _windowsItem.Text = L("Windows 经典动态");
        _linkStyleItem.Text = L("链接样式");
        _linkCircleItem.Text = L("极简圆环");
        _linkHandItem.Text = L("灵动手型");
        _shellFallbackItem.Text = L("系统界面使用备用指针");
        _fullscreenPauseItem.Text = L("全屏游戏与视频时自动避让");
        _diagnosticsItem.Text = L("显示性能信息");
        _moreItem.Text = L("更多选项");
        _checkUpdatesItem.Text = L("检查更新…");
        _exitItem.Text = L("退出");
        _notifyIcon.Visible = settings.ShowTrayIcon;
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
            _fullscreenPauseItem.Enabled = !settings.CompatibilityMode;
            _fullscreenPauseItem.Checked = settings.EffectivePauseInFullscreen;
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
        new(new ToolStripMenuItem(L(label)), preset);

    private static string L(string value) => Localization.Text(value);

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

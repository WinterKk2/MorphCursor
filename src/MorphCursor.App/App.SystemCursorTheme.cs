using System.Diagnostics;
using MorphCursor.App.Services;

namespace MorphCursor.App;

public partial class App
{
    private void BindSystemCursorThemeControls(SettingsWindow window)
    {
        window.InstallSystemCursorButton.Click += (_, _) => ChangeSystemCursorTheme(restore: false);
        window.RestoreSystemCursorButton.Click += (_, _) => ChangeSystemCursorTheme(restore: true);
        RefreshSystemCursorThemeControls();
    }

    private void RefreshSystemCursorThemeControls()
    {
        if (_settingsWindow is not { } window || _systemCursorMode is null) return;
        var (installed, backup) = _systemCursorMode.GetThemeStatus();
        window.ThemeDetails.Tag = installed ? L("已安装 · 更新或还原") : backup ? L("已有备份 · 可还原") : L("退出后也保留外观，支持还原");
        window.SystemCursorThemeStatus.Text = installed
            ? L("已安装静态指针，退出后仍生效。更换配色或大小后，可点下方按钮更新。")
            : backup ? L("检测到备份，Windows 指针与安装时不同。可还原安装前的方案。")
            : L("将当前主题保存为 Windows 静态指针，退出后仍生效。可随时还原安装前的方案。");
        window.InstallSystemCursorButton.Content = backup ? L("更新当前主题") : L("安装当前主题");
        window.InstallSystemCursorButton.IsEnabled = !_setupBusy;
        window.RestoreSystemCursorButton.IsEnabled = backup && !_setupBusy;
    }

    private void ChangeSystemCursorTheme(bool restore)
    {
        if (_setupBusy || _switchingUpdate || _updateCancellation is not null || _pointerYielded ||
            _settings is null || _systemCursorMode is null)
        {
            SetSystemCursorThemeStatus("正在处理其他操作，请稍后重试。", true);
            return;
        }

        _setupBusy = true;
        RefreshAccessControls();
        var success = false;
        try
        {
            EndAccessFrame();
            _systemCursorMode.ChangePersistentTheme(restore ? null : _settings);
            success = true;
        }
        catch (Exception ex) when (SystemCursorModeService.IsThemeError(ex))
        {
            Debug.WriteLine(ex);
        }
        finally
        {
            _setupBusy = false;
            // Resume even if paused. UpdateNativeCursorMode respects pause,
            // fullscreen and native visibility, and takes a fresh snapshot.
            UpdateNativeCursorMode();
            if (_cursorModeEnabled) _overlayWindow?.RefreshShell();
            RefreshAccessControls();
            RefreshSystemCursorThemeControls();
        }

        SetSystemCursorThemeStatus(success
            ? (restore ? "已还原安装前的 Windows 指针。" : "已安装静态指针，退出 MorphCursor 后仍生效。")
            : "操作未完成。请检查备份与目录权限，重启后再试。", !success);
    }

    private void SetSystemCursorThemeStatus(string message, bool error)
    {
        if (_settingsWindow is not { } window) return;
        window.SystemCursorThemeStatus.Text = Localization.Text(message);
        window.SystemCursorThemeStatus.Foreground = error
            ? System.Windows.Media.Brushes.Firebrick : System.Windows.Media.Brushes.DarkSlateGray;
    }

    private static string L(string value) => Localization.Text(value);
}

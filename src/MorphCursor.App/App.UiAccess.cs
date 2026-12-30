using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using MorphCursor.App.Interop;
using MorphCursor.App.Rendering;
using MorphCursor.App.Services;
using MorphCursor.Core;

namespace MorphCursor.App;

public partial class App
{
    // This permission is a local opt-in, never imported from a theme.
    private string UiAccessPreference => Path.Combine(
        Path.GetDirectoryName(_settingsStore!.UserSettingsPath)!, "uiaccess.enabled");

    private PointerChannel? _channel;
    private Process? _pointerHost;
    private ShellCursorAnimator? _accessAnimator;
    private DispatcherTimer? _accessTimer;
    private long _launchTime;
    private bool _hostReady, _usingUiAccess;
    private readonly FrameRetry _accessRetry = new();
    private const string AccessReady = "UIAccess 已就绪。遇到遮挡时自动使用备用指针。";
    private string _accessStatus = "已关闭。系统界面沿用原有备用指针设置。";

    private bool _setupBusy;

    private void BindUiAccess(SettingsWindow window)
    {
        window.UiAccessStatus.ToolTip = PointerHost.InstalledPath;
        window.UiAccessBox.Click += async (_, _) =>
        {
            if (window.UiAccessBox.IsChecked == true) await EnableUiAccessAsync();
            else if (SaveAccessPreference(false)) StopUiAccess("已关闭。系统界面沿用原有备用指针设置。");
        };
        window.RetryUiAccess.Click += async (_, _) => await EnableUiAccessAsync();
        window.RemoveUiAccess.Click += async (_, _) =>
        {
            if (!LocalPointerSetup.HasReceipt || !SaveAccessPreference(false)) return;
            StopUiAccess("已切回备用指针。");
            await RunLocalSetupAsync(remove: true);
        };
        RefreshAccessControls();
    }

    private void RefreshAccessControls()
    {
        if (_settingsWindow is not { } window || _settingsStore == null) return;
        bool installed = File.Exists(PointerHost.InstalledPath);
        bool local = LocalPointerSetup.HasReceipt;
        bool enabled = File.Exists(UiAccessPreference);
        bool offerInstall = !installed && !local && PointerSigning.Available;
        window.ShellDetails.Tag = enabled ? L("已选择 UIAccess · 查看状态") : L("备用指针、UIAccess 辅助显示");
        window.UiAccessBox.IsChecked = enabled;
        window.UiAccessBox.IsEnabled = !_setupBusy;
        window.UiAccessBox.Content = offerInstall ? L("安装并启用 UIAccess") : L("优先使用 UIAccess 辅助显示");
        window.UiAccessHint.Text = offerInstall
            ? L("首次需管理员确认。将安装指针组件，并在本机受信任的根证书库添加自签名代码签名证书，影响所有用户。")
            : local ? L("关闭开关仅停用辅助显示。卸载会同时移除本机签名证书。")
                    : L("需隐藏原生指针并启用备用指针。仅显示指针，不接管输入。");
        window.UiAccessStatus.Text = enabled && !_setupBusy &&
            _settings is not { HideNativeCursor: true, ShellCursorFallback: true }
            ? L("辅助显示尚未生效。请开启「隐藏 Windows 原生指针」和「系统界面使用备用指针」。")
            : L(_accessStatus);
        window.RetryUiAccess.Visibility = enabled && !_setupBusy
            ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        window.RetryUiAccess.Content = offerInstall ? L("开始安装") : L("重新检测");
        window.RemoveUiAccess.Visibility = local
            ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        window.RemoveUiAccess.IsEnabled = !_setupBusy;
    }

    private bool SaveAccessPreference(bool enabled)
    {
        try
        {
            if (enabled)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(UiAccessPreference)!);
                File.WriteAllText(UiAccessPreference, "enabled");
            }
            else File.Delete(UiAccessPreference);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetAccessStatus("无法保存开关，请检查配置目录的写入权限。");
            return false;
        }
    }

    private async Task EnableUiAccessAsync()
    {
        if (_setupBusy) return;
        if (_settings is not { HideNativeCursor: true, ShellCursorFallback: true })
        {
            SetAccessStatus("请先开启「隐藏 Windows 原生指针」和「系统界面使用备用指针」。");
            return;
        }
        if (!File.Exists(PointerHost.InstalledPath) && PointerSigning.Available)
        {
            if (LocalPointerSetup.HasReceipt)
            {
                SetAccessStatus("上次安装未完成，请先卸载组件和证书。");
                return;
            }
            if (!await RunLocalSetupAsync(remove: false)) return;
        }
        if (!_pointerYielded && SaveAccessPreference(true)) StartUiAccess();
    }

    // No elevation on startup, theme import, retry timers or a programmatic
    // IsChecked change. Only explicit clicks can reach this method.
    private async Task<bool> RunLocalSetupAsync(bool remove)
    {
        if (_setupBusy || _switchingUpdate || _updateCancellation != null)
        {
            SetAccessStatus("请等待当前操作完成后再试。");
            return false;
        }
        var exe = Environment.ProcessPath;
        if (exe == null || !Path.GetFileName(exe).Equals("MorphCursor.exe", StringComparison.OrdinalIgnoreCase))
        {
            SetAccessStatus("请使用完整的 MorphCursor.exe 运行安装。");
            return false;
        }
        _setupBusy = true;
        SetAccessStatus(remove ? "正在等待管理员确认卸载…" : "正在等待管理员确认安装和证书信任…");
        try
        {
            using var setup = Process.Start(new ProcessStartInfo(exe,
                remove ? LocalPointerSetup.Remove : LocalPointerSetup.Install)
            {
                UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(exe)!,
                WindowStyle = ProcessWindowStyle.Normal
            }) ?? throw new InvalidOperationException();
            await setup.WaitForExitAsync();
            if (setup.ExitCode == 1223) SetAccessStatus("已取消，继续使用原有备用指针。");
            else if (setup.ExitCode != 0) SetAccessStatus("操作未完成，继续使用原有备用指针。");
            else SetAccessStatus(remove ? "已卸载组件和本机签名证书。" : "安装完成，正在检测权限…");
            return setup.ExitCode == 0;
        }
        catch (Exception ex) when (IsAccessError(ex))
        {
            SetAccessStatus(ex is Win32Exception { NativeErrorCode: 1223 }
                ? "已取消管理员授权，继续使用原有备用指针。"
                : "无法启动安装程序，继续使用原有备用指针。");
            return false;
        }
        finally
        {
            _setupBusy = false;
            RefreshAccessControls();
        }
    }

    private void SetAccessStatus(string status)
    {
        _accessStatus = status;
        RefreshAccessControls();
    }

    private void StartUiAccess()
    {
        if (_pointerYielded || !File.Exists(UiAccessPreference)) return;
        if (_channel != null) StopUiAccess("正在重新检测组件…");
        try
        {
            _channel = new PointerChannel();
            _channel.SetExcludeFromCapture(_settings?.ExcludeFromCapture ?? true);
            _launchTime = PointerChannel.Now;
            _pointerHost = PointerHost.Start(_channel);
            _accessTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _accessTimer.Tick += CheckUiAccess;
            _accessTimer.Start();
            SetAccessStatus("正在等待 Windows 确认 UIAccess 权限…");
        }
        catch (Exception ex) when (IsAccessError(ex))
        {
            Debug.WriteLine(ex);
            var why = ex switch
            {
                FileNotFoundException => "未安装已签名组件。",
                InvalidOperationException => ex.Message,
                Win32Exception win32 => $"Windows 未能启动组件（{win32.NativeErrorCode}）。",
                _ => "无法连接指针显示组件。"
            };
            StopUiAccess(why + "当前使用备用指针。");
        }
    }

    private static bool IsAccessError(Exception ex) => ex is IOException or UnauthorizedAccessException
        or InvalidOperationException or ExternalException or ArgumentException or NotSupportedException;

    private void CheckUiAccess(object? sender, EventArgs args)
    {
        if (_channel == null || _pointerHost == null) return;
        try
        {
            if (_pointerHost.HasExited)
            {
                StopUiAccess("UIAccess 组件已退出，已恢复原有设置。");
                return;
            }
            if (!_channel.Pulse())
            {
                if (_hostReady)
                {
                    // A delayed heartbeat is not a permanent failure. Keep
                    // the fallback visible while revalidating this same host.
                    _hostReady = false;
                    _launchTime = PointerChannel.Now;
                    EndAccessFrame();
                    UpdateNativeCursorMode();
                    _overlayWindow?.RefreshShell();
                }
                else if (PointerChannel.Now - _launchTime > 4000)
                    StopUiAccess("组件未响应或未获得 UIAccess，已恢复原有设置。");
                return;
            }
            if (!_hostReady)
            {
                NativeMethods.GetWindowThreadProcessId(_channel.Window, out var pid);
                if (pid != _pointerHost.Id)
                {
                    StopUiAccess("无法验证 UIAccess 窗口，已恢复原有设置。");
                    return;
                }
                ProtectedShellDetector.PointerHostWindow = _channel.Window;
                _hostReady = true;
                SetAccessStatus(AccessReady);
                _overlayWindow?.RefreshShell();
            }
            // Start can briefly obscure the first frame and then keep the
            // very same HWND and focus for the entire lifetime of the menu.
            // Wake the renderer; only a new acknowledgement may hide fallback.
            if (_accessRetry.Waiting && AccessEligible && _accessRetry.TryResume(PointerChannel.Now))
                _overlayWindow?.RefreshShell();
            if (_channel.ReadFrameState(_usingUiAccess) == PointerFrameState.Rejected)
            {
                BlockCurrentSurface();
                UpdateNativeCursorMode();
            }
        }
        catch (Exception ex) when (IsAccessError(ex))
        {
            StopUiAccess("组件连接已中断，已恢复原有设置。");
        }
    }

    private void BlockCurrentSurface()
    {
        _accessRetry.Block(PointerChannel.Now);
        EndAccessFrame();
        SetAccessStatus("辅助显示暂时受阻，已启用备用指针，将自动重试。");
        _overlayWindow?.RefreshShell();
    }

    private void EndAccessFrame()
    {
        _channel?.Hide();
        _accessAnimator?.Reset();
        _usingUiAccess = false;
    }

    private void StopUiAccess(string status, bool refresh = true)
    {
        _accessTimer?.Stop();
        _accessTimer = null;
        ProtectedShellDetector.PointerHostWindow = 0;
        _usingUiAccess = _hostReady = false;
        _accessRetry.Reset();
        _accessAnimator = null;
        _channel?.Dispose();
        _channel = null;
        _pointerHost?.Dispose();
        _pointerHost = null;
        SetAccessStatus(status);
        if (refresh)
        {
            UpdateNativeCursorMode();
            _overlayWindow?.RefreshShell();
        }
    }

    private bool CanUseUiAccess => !_accessRetry.Waiting && AccessEligible;

    private bool AccessEligible => _hostReady && !_pointerYielded &&
        AllowsUiAccess(_settings, _cursorModeEnabled, _secureDesktopActive,
            _hit.IsProtected, _hit.IsElevated, _fullscreenYieldActive, _hit.StaticOnly, _hit.TaskView);

    internal static bool AllowsUiAccess(CursorSettings? settings, bool running, bool secure,
        bool shell, bool elevated, bool fullscreen, bool staticOnly = false, bool taskView = false) =>
        running && !secure && !staticOnly && !taskView && shell && !elevated &&
        settings is { HideNativeCursor: true, ShellCursorFallback: true } &&
        !(settings.PauseInFullscreen && fullscreen);

    internal static bool SupportsUiAccessFrame(CursorSnapshot snapshot, CursorSettings settings, uint dpi) =>
        ShellCursorAnimator.Slot(snapshot, viaHelper: true) != 0 &&
        ShellCursorAnimator.FrameSize(settings, dpi, snapshot.State) <= PointerChannel.MaxSide;

    // Preserve the previous native mode until the first frame is confirmed.
    // On entry from the desktop the cursor is already transparent. On entry
    // from a native fallback the last visible image stays in place instead.
    private PointerFrameState SyncAccessFrame()
    {
        if (_channel is not { Active: true } channel) return PointerFrameState.Inactive;
        if (!CanUseUiAccess)
        {
            EndAccessFrame();
            return PointerFrameState.Inactive;
        }
        var state = channel.ReadFrameState(_usingUiAccess);
        switch (state)
        {
            case PointerFrameState.Rejected:
                BlockCurrentSurface();
                break;
            case PointerFrameState.Presented:
                _usingUiAccess = true;
                _accessRetry.Reset();
                if (_accessStatus != AccessReady) SetAccessStatus(AccessReady);
                break;
        }
        return state;
    }

    private bool RenderShellFrame(CursorSnapshot snapshot, long ticks, float delta, FinderFrame finding)
    {
        if (_systemCursorMode == null || _settings == null || _pointerYielded) return false;
        try
        {
            if (CanUseUiAccess && _channel is { } channel &&
                SupportsUiAccessFrame(snapshot, _settings, _hit.Dpi))
            {
                var state = channel.ReadFrameState(_usingUiAccess);
                if (state != PointerFrameState.Rejected)
                {
                    _accessAnimator ??= new ShellCursorAnimator();
                    var moving = _accessAnimator.Step(snapshot, _settings, _hit.Dpi,
                        ticks, delta, channel.Submit, finding, viaHelper: true);
                    if (_accessAnimator.PositionOnly) channel.UpdatePosition();
                    // Step always submits the first frame after Reset. Keep
                    // rendering even at rest until the bounded wait ends.
                    if (state == PointerFrameState.Inactive) state = channel.ReadFrameState();
                    if (state == PointerFrameState.Pending) return true;
                    if (state == PointerFrameState.Presented)
                    {
                        if (!_usingUiAccess) UpdateNativeCursorMode();
                        return moving;
                    }
                }
                BlockCurrentSurface();
                UpdateNativeCursorMode();
            }
            else if (CanUseUiAccess && (!snapshot.IsVisible || snapshot.State == CursorState.Unknown))
            {
                // An opening flyout can briefly report no standard shape.
                // A confirmed next frame cancels the pending fallback. Never
                // keep restarting the timer or leave all slots transparent.
                EndAccessFrame();
                if (!_systemCursorMode.ShowingShellTheme && !_shellModeUpdatePending)
                    QueueNativeCursorModeUpdate();
                return false;
            }
            else if (_channel?.Active == true || (CanUseUiAccess &&
                (_shellModeUpdatePending || !_systemCursorMode.ShowingShellTheme)))
            {
                // Unsupported shapes and oversized images need a native
                // cursor immediately, even on direct entry with no Submit.
                EndAccessFrame();
                UpdateNativeCursorMode();
            }
        }
        catch (Exception ex) when (IsAccessError(ex) || ex is OutOfMemoryException)
        {
            Debug.WriteLine(ex);
            StopUiAccess("动效绘制失败，已恢复原有设置。");
        }
        return _systemCursorMode.UpdateShellFrame(snapshot, ticks, delta, finding);
    }
}

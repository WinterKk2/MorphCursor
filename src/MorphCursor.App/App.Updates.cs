using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using MorphCursor.App.Services;

namespace MorphCursor.App;

public partial class App
{
    internal static bool UsesTrialProfile =>
#if MORPHCURSOR_PREVIEW
        true;
#else
        File.Exists(Path.Combine(AppContext.BaseDirectory, "MorphCursor.preview"));
#endif

    private DispatcherTimer? _updateTimer;
    private DispatcherTimer? _betaTimer;
    private DispatcherTimer? _notesTimer;
    private ReleaseNotesWindow? _notesWindow;
    private BetaNoticeWindow? _betaWindow;
    private BetaRelease? _availableBeta;

    // Schedule only after a confirmed handoff. A background update must
    // never require dismissal to finish, or interrupt fullscreen work.
    private void ScheduleReleaseNotes()
    {
        _notesTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _notesTimer.Tick += (_, _) =>
        {
            if (_notesTimer == null) return;
            if (_secureDesktopActive || _fullscreenYieldActive ||
                FullscreenDetector.IsFullscreenForegroundActive(0, 0))
            {
                _notesTimer.Interval = TimeSpan.FromSeconds(5);
                return;
            }
            ShowReleaseNotes(updated: true);
        };
        _notesTimer.Start();
    }

    private void ShowReleaseNotes(bool updated)
    {
        _notesTimer?.Stop();
        _notesTimer = null;
        if (_switchingUpdate || Dispatcher.HasShutdownStarted) return;
        if (_notesWindow != null)
        {
            if (!updated) _notesWindow.Activate();
            return;
        }
        try
        {
            var notes = new ReleaseNotesWindow(updated) { ShowActivated = !updated };
            if (_settingsWindow is { IsVisible: true, WindowState: not WindowState.Minimized } owner)
            {
                notes.Owner = owner;
                notes.ShowInTaskbar = false;
                notes.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            notes.Closed += (_, _) => _notesWindow = null;
            _notesWindow = notes;
            notes.Show();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or
            Win32Exception or System.Windows.Markup.XamlParseException)
        {
            _notesWindow = null;
            Debug.WriteLine(ex);
            SetUpdateStatus($"当前版本 v{GitHubUpdates.Current}，可在 GitHub 查看更新说明。");
        }
    }

    private CancellationTokenSource? _updateCancellation;
    private StableRelease? _availableRelease;
    private bool _switchingUpdate;
    private bool _receivingUpdate;
    private bool _pointerYielded;
    private string _updateStatus = "检查 GitHub 上的最新正式版";
    private int? _updatePercent;
    // Never enable automatic code updates via an imported theme.
    private string UpdatePreference => Path.Combine(
        Path.GetDirectoryName(_settingsStore!.UserSettingsPath)!, "auto-update.enabled");
    private string UpdateCheckState => Path.Combine(
        Path.GetDirectoryName(_settingsStore!.UserSettingsPath)!, "update-check.json");
    private string BetaCheckState => Path.Combine(
        Path.GetDirectoryName(_settingsStore!.UserSettingsPath)!, "beta-check.json");
    private string BetaDismissedState => Path.Combine(
        Path.GetDirectoryName(_settingsStore!.UserSettingsPath)!, "beta-notice-dismissed.txt");

    private void InitializeUpdates()
    {
        _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _updateTimer.Tick += async (_, _) =>
        {
            _updateTimer.Interval = TimeSpan.FromDays(1);
            if (!File.Exists(UpdatePreference) || _updateCancellation is not null)
                return;
            if (_fullscreenYieldActive || _secureDesktopActive)
            {
                _updateTimer.Interval = TimeSpan.FromMinutes(10);
                return;
            }
            await RunUpdateAsync(automatic: true);
        };
        if (File.Exists(UpdatePreference))
            _updateTimer.Start();

        if (!UsesTrialProfile)
        {
            _betaTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(25) };
            _betaTimer.Tick += async (_, _) =>
            {
                _betaTimer.Interval = TimeSpan.FromDays(1);
                if (_switchingUpdate || Dispatcher.HasShutdownStarted)
                    return;
                if (_fullscreenYieldActive || _secureDesktopActive ||
                    FullscreenDetector.IsFullscreenForegroundActive(0, 0))
                {
                    _betaTimer.Interval = TimeSpan.FromMinutes(10);
                    return;
                }
                await CheckBetaNoticeAsync();
            };
            _betaTimer.Start();
        }
    }

    private string? ReadDismissedBetaTag()
    {
        try
        {
            return File.Exists(BetaDismissedState)
                ? File.ReadAllText(BetaDismissedState).Trim()
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex);
            return null;
        }
    }

    private void DismissBetaTag(string tag)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BetaDismissedState)!);
            File.WriteAllText(BetaDismissedState, tag);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(ex);
        }
    }

    private async Task CheckBetaNoticeAsync()
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var beta = await GitHubUpdates.CheckBetaAsync(cts.Token, BetaCheckState);
            if (beta is null) return;
            _availableBeta = beta;
            RefreshUpdateControls();
            if (!string.Equals(ReadDismissedBetaTag(), beta.Tag, StringComparison.Ordinal))
                ShowBetaNotice(beta, automatic: true);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or System.Text.Json.JsonException)
        {
            Debug.WriteLine(ex);
        }
    }

    private void ShowBetaNotice(BetaRelease beta, bool automatic)
    {
        if (_switchingUpdate || Dispatcher.HasShutdownStarted) return;
        if (automatic && (_fullscreenYieldActive || _secureDesktopActive ||
            FullscreenDetector.IsFullscreenForegroundActive(0, 0)))
            return;
        if (_betaWindow is not null)
        {
            if (!automatic) _betaWindow.Activate();
            return;
        }
        try
        {
            var notice = new BetaNoticeWindow(beta, DismissBetaTag) { ShowActivated = !automatic };
            if (!automatic && _settingsWindow is { IsVisible: true, WindowState: not WindowState.Minimized } owner)
            {
                notice.Owner = owner;
                notice.ShowInTaskbar = false;
                notice.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }
            notice.Closed += (_, _) => _betaWindow = null;
            _betaWindow = notice;
            notice.Show();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception or System.Windows.Markup.XamlParseException)
        {
            _betaWindow = null;
            Debug.WriteLine(ex);
        }
    }

    private void BindUpdateControls(SettingsWindow window)
    {
        window.ReleaseNotesButton.Click += (_, _) => ShowReleaseNotes(updated: false);
        window.AutoUpdateBox.IsChecked = File.Exists(UpdatePreference);
        window.AutoUpdateBox.Click += (_, _) =>
        {
            try
            {
                if (window.AutoUpdateBox.IsChecked == true)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(UpdatePreference)!);
                    File.WriteAllText(UpdatePreference, "stable");
                    if (_updateTimer != null)
                    {
                        _updateTimer.Interval = TimeSpan.FromSeconds(15);
                        _updateTimer.Start();
                    }
                    SetUpdateStatus("稍后检查更新，此后每 24 小时检查一次。");
                }
                else
                {
                    File.Delete(UpdatePreference);
                    _updateTimer?.Stop();
                    SetUpdateStatus("已关闭自动更新，可随时手动检查。");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                window.AutoUpdateBox.IsChecked = File.Exists(UpdatePreference);
                SetUpdateStatus("无法保存自动更新设置，请检查目录权限。");
            }
        };
        window.UpdateButton.Click += async (_, _) =>
        {
            if (_updateCancellation is not null)
                _updateCancellation.Cancel();
            else
                await RunUpdateAsync(install: _availableRelease is not null);
        };
        window.BetaNoticeButton.Click += (_, _) =>
        {
            if (_availableBeta is { } beta)
                ShowBetaNotice(beta, automatic: false);
        };
        RefreshUpdateControls();
    }

    private async void OpenUpdateCheck()
    {
        if (_switchingUpdate) return;
        OpenSettings();
        _settingsWindow?.ShowUpdatePage();
        if (_updateCancellation is null)
            await RunUpdateAsync();
    }

    private void SetUpdateStatus(string message, int? percent = null)
    {
        _updateStatus = message;
        _updatePercent = percent;
        RefreshUpdateControls();
    }

    private void RefreshUpdateControls()
    {
        if (_settingsWindow is not { } window) return;
        window.UpdateStatusText.Text = LocalizeUpdateStatus(_updateStatus);
        window.UpdateProgress.Visibility = _updatePercent.HasValue ? Visibility.Visible : Visibility.Collapsed;
        window.UpdateProgress.Value = _updatePercent ?? 0;
        window.AutoUpdateBox.IsEnabled = _updateCancellation is null;
        window.UpdateButton.IsEnabled = !_switchingUpdate;
        window.UpdateButton.Content = _switchingUpdate ? L("切换中") :
            _updateCancellation is not null ? L("取消") :
            _availableRelease is null ? L("检查更新") : L("立即更新");
        if (_availableBeta is { } beta)
        {
            window.BetaNoticeBanner.Visibility = Visibility.Visible;
            var english = Localization.Current == MorphCursor.Core.UiLanguage.English;
            window.BetaNoticeText.Text = english
                ? $"Rust rewrite Beta {beta.Tag} is available to try (side-by-side)."
                : $"发现 Rust 重构测试版 {beta.Tag}（独立运行，不覆盖正式版）";
            window.BetaNoticeButton.Content = english ? "View Beta" : "了解与下载";
        }
        else
        {
            window.BetaNoticeBanner.Visibility = Visibility.Collapsed;
        }
    }

    private static string LocalizeUpdateStatus(string message)
    {
        if (Localization.Current == MorphCursor.Core.UiLanguage.Chinese)
            return message;
        if (message.StartsWith("已更新至 v", StringComparison.Ordinal))
            return message.Replace("已更新至 v", "Updated to v", StringComparison.Ordinal);
        if (message.StartsWith("当前版本 v", StringComparison.Ordinal))
            return message.Replace("当前版本 v", "Current version v", StringComparison.Ordinal)
                .Replace("，可在 GitHub 查看更新说明。", ". View release notes on GitHub.", StringComparison.Ordinal);
        if (message.StartsWith("准备下载 v", StringComparison.Ordinal))
            return message.Replace("准备下载 v", "Preparing to download v", StringComparison.Ordinal).Replace("…", "…", StringComparison.Ordinal);
        if (message.StartsWith("仓库正式版 v", StringComparison.Ordinal))
            return message.Replace("仓库正式版 v", "Stable release v", StringComparison.Ordinal)
                .Replace("，当前无需更新。", ". You are up to date.", StringComparison.Ordinal);
        if (message.StartsWith("发现新版本 v", StringComparison.Ordinal))
            return message.Replace("发现新版本 v", "New version v", StringComparison.Ordinal).Replace("·", "·", StringComparison.Ordinal);
        if (message.StartsWith("正在下载 v", StringComparison.Ordinal))
            return message.Replace("正在下载 v", "Downloading v", StringComparison.Ordinal);
        if (message.StartsWith("已推迟更新，可手动切换至 v", StringComparison.Ordinal))
            return message.Replace("已推迟更新，可手动切换至 v", "Update postponed. Switch to v", StringComparison.Ordinal).Replace("。", " manually.", StringComparison.Ordinal);
        if (message.StartsWith("正在切换至 v", StringComparison.Ordinal))
            return message.Replace("正在切换至 v", "Switching to v", StringComparison.Ordinal)
                .Replace("，保留当前配置…", " while keeping your settings…", StringComparison.Ordinal);
        if (message.StartsWith("GitHub 暂时限制了请求频率", StringComparison.Ordinal))
            return message.Replace("GitHub 暂时限制了请求频率", "GitHub is rate-limiting requests", StringComparison.Ordinal)
                .Replace("，请在", ". Retry in ", StringComparison.Ordinal)
                .Replace("后重试。", ".", StringComparison.Ordinal);
        if (message.StartsWith("刚刚已经检查过更新", StringComparison.Ordinal))
            return message.Replace("刚刚已经检查过更新", "An update check just ran", StringComparison.Ordinal)
                .Replace("，请在", ". Retry in ", StringComparison.Ordinal)
                .Replace("后重试。", ".", StringComparison.Ordinal);
        return message switch
        {
            "检查 GitHub 上的最新正式版" => "Check GitHub for the latest stable release",
            "稍后检查更新，此后每 24 小时检查一次。" => "Updates will be checked later and every 24 hours after that.",
            "已关闭自动更新，可随时手动检查。" => "Automatic updates are off. You can check manually at any time.",
            "无法保存自动更新设置，请检查目录权限。" => "Could not save automatic update settings. Check folder permissions.",
            "正在检查 GitHub 正式版…" => "Checking the stable release on GitHub…",
            "正在校验并准备新版…" => "Verifying and preparing the new version…",
            "已取消更新或请求超时。" => "Update cancelled or request timed out.",
            "连接超时，请重试。" => "The connection timed out. Try again.",
            "无法连接 GitHub，请检查网络后重试。" => "Could not connect to GitHub. Check your network and try again.",
            "当前目录不可写，请将程序移到有写入权限的目录。" => "This folder is not writable. Move the program to a writable folder.",
            "更新未完成，请稍后重试。" => "The update did not finish. Try again later.",
            "无法写入更新，请检查可用空间和目录权限。" => "Could not write the update. Check free space and folder permissions.",
            "未能切换新版，请检查目录权限和备份文件。" => "Could not switch to the new version. Check folder permissions and the backup file.",
            _ => L(message)
        };
    }

    private async Task RunUpdateAsync(bool automatic = false, bool install = false)
    {
        if (_setupBusy || _updateCancellation != null || _systemCursorMode == null) return;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        _updateCancellation = cancellation;
        var token = cancellation.Token;
        string? stage = null;
        try
        {
            var requested = install ? _availableRelease : null;
            _availableRelease = null;
            if (requested is null)
                SetUpdateStatus("正在检查 GitHub 正式版…");
            else
                SetUpdateStatus($"准备下载 v{requested.Version}…");
            var latest = requested ?? await GitHubUpdates.CheckAsync(token, UpdateCheckState);
            if (!latest.IsNewerThan(GitHubUpdates.Current))
            {
                SetUpdateStatus($"仓库正式版 v{latest.Version}，当前无需更新。");
                return;
            }

            _availableRelease = latest;
            if ((!automatic && latest != requested) || (automatic && (_fullscreenYieldActive || _secureDesktopActive)))
            {
                if (automatic && _updateTimer != null)
                    _updateTimer.Interval = TimeSpan.FromMinutes(10);
                SetUpdateStatus($"发现新版本 v{latest.Version} · {latest.Size / 1048576d:0.0} MB");
                return;
            }

            cancellation.CancelAfter(TimeSpan.FromMinutes(10));
            SetUpdateStatus($"正在下载 v{latest.Version}…", 0);
            stage = Path.Combine(AppContext.BaseDirectory, $".MorphCursor-{Guid.NewGuid():N}.exe");
            var progress = new Progress<int>(value =>
            {
                if (_updateCancellation == cancellation && !_switchingUpdate)
                    SetUpdateStatus(value < 100 ? $"正在下载 v{latest.Version} · {value}%" : "正在校验并准备新版…", value);
            });
            await Task.Run(() => GitHubUpdates.DownloadAsync(latest, stage, progress, token), token);
            token.ThrowIfCancellationRequested();
            if (automatic && (_fullscreenYieldActive || _secureDesktopActive || !File.Exists(UpdatePreference)))
            {
                SetUpdateStatus($"已推迟更新，可手动切换至 v{latest.Version}。");
                if (_updateTimer != null) _updateTimer.Interval = TimeSpan.FromMinutes(10);
                return;
            }
            FlushSettingsSave();
            if (_pendingSave is not null)
                throw new IOException("设置未保存，已停止更新。");
            // Keep trial preferences isolated even after installing a stable executable.
            if (UsesTrialProfile && !File.Exists(Path.Combine(AppContext.BaseDirectory, "MorphCursor.preview")))
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "MorphCursor.preview"),
                    new DirectoryInfo(Path.GetDirectoryName(_settingsStore!.UserSettingsPath)!).Name);
            _switchingUpdate = true;
            SetUpdateStatus($"正在切换至 v{latest.Version}，保留当前配置…");
            if (_settingsWindow != null) _settingsWindow.IsEnabled = false;
            await UpdateHandoff.InstallAsync(stage, _systemCursorMode.Session, !_cursorModeEnabled,
                _settingsWindow is null || _settingsWindow.WindowState == WindowState.Minimized,
                YieldForUpdate, ReclaimAfterUpdate);
            _systemCursorMode.CompleteHandoff();
            Shutdown();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            if (automatic && ex is GitHubRateLimitException rateLimit)
                ScheduleAutomaticRetry(rateLimit.RetryAt);
            else if (automatic && ex is GitHubUpdateCheckThrottledException throttled)
                ScheduleAutomaticRetry(throttled.RetryAt);
            SetUpdateStatus(ex switch
            {
                OperationCanceledException => cancellation.IsCancellationRequested ? "已取消更新或请求超时。" : "连接超时，请重试。",
                GitHubRateLimitException rate => FormatUpdateRetryMessage("GitHub 暂时限制了请求频率", rate.RetryAt),
                GitHubUpdateCheckThrottledException throttled => FormatUpdateRetryMessage("刚刚已经检查过更新", throttled.RetryAt),
                HttpRequestException { StatusCode: System.Net.HttpStatusCode.Forbidden or
                    System.Net.HttpStatusCode.TooManyRequests } => "GitHub 暂时限制了请求频率，请稍后重试。",
                HttpRequestException => "无法连接 GitHub，请检查网络后重试。",
                UnauthorizedAccessException => "当前目录不可写，请将程序移到有写入权限的目录。",
                InvalidDataException or UpdateRolledBackException => ex.Message,
                IOException or Win32Exception when _switchingUpdate => "未能切换新版，请检查目录权限和备份文件。",
                IOException => "无法写入更新，请检查可用空间和目录权限。",
                _ => "更新未完成，请稍后重试。"
            });
        }
        finally
        {
            if (stage != null)
            {
                try { File.Delete(stage); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex); }
            }
            _updateCancellation = null;
            _switchingUpdate = false;
            if (_settingsWindow != null) _settingsWindow.IsEnabled = true;
            RefreshUpdateControls();
        }
    }

    private void ScheduleAutomaticRetry(DateTimeOffset retryAt)
    {
        if (_updateTimer is null) return;
        var delay = retryAt - DateTimeOffset.UtcNow;
        _updateTimer.Interval = delay > TimeSpan.FromMinutes(1) ? delay : TimeSpan.FromMinutes(1);
    }

    private static string FormatUpdateRetryMessage(string prefix, DateTimeOffset retryAt)
    {
        var delay = retryAt - DateTimeOffset.UtcNow;
        if (delay <= TimeSpan.FromMinutes(1)) return $"{prefix}，请在 1 分钟后重试。";
        if (delay < TimeSpan.FromHours(1))
            return $"{prefix}，请在 {Math.Ceiling(delay.TotalMinutes):0} 分钟后重试。";
        return $"{prefix}，请在 {retryAt.ToLocalTime():HH:mm} 后重试。";
    }

    private void YieldForUpdate()
    {
        _secureSchemeSyncTimer?.Stop();
        _pointerYielded = true;
        StopUiAccess("", refresh: false);
        _overlayWindow?.SetPaused(true);
        _statisticsStore?.Flush();
        _overlayWindow?.Close();
        _overlayWindow = null;
        _trayIcon?.Dispose();
        _trayIcon = null;
        if (_settings!.HideNativeCursor)
            _systemCursorMode!.ApplyShellTheme(_settings, _hit.Dpi);
        _singleInstance?.Dispose();
        _singleInstance = null;
    }

    private void ReclaimAfterUpdate()
    {
        _singleInstance ??= SingleInstanceService.Acquire();
        if (!_singleInstance.IsPrimaryInstance)
        {
            Shutdown(1);
            return;
        }
        _singleInstance.ListenForActivation(() => Dispatcher.BeginInvoke(OpenSettings));
        _pointerYielded = false;
        _systemCursorMode!.Restore();
        _hit = new(false, false, 96);
        _fullscreenYieldActive = false;
        StartPointerAndTray();
    }

    private static void UpdateInstalledVersion()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Uninstall\MorphCursor", writable: true);
            if (key?.GetValue("InstallLocation") is string installed &&
                string.Equals(Path.TrimEndingDirectorySeparator(installed),
                    Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), StringComparison.OrdinalIgnoreCase))
                key.SetValue("DisplayVersion", GitHubUpdates.Current);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Debug.WriteLine(ex);
        }
    }
}

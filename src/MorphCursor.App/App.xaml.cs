using System.Windows;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using MorphCursor.App.Configuration;
using MorphCursor.App.Diagnostics;
using MorphCursor.App.Interop;
using MorphCursor.App.Services;
using MorphCursor.Core;

namespace MorphCursor.App;

public partial class App : System.Windows.Application
{
    private MorphCursor.Core.CursorSettings? _settings;
    private SettingsStore? _settingsStore;
    private KeyStatisticsStore? _statisticsStore;
    private PresetProfiles? _presetProfiles;
    private OverlayWindow? _overlayWindow;
    private SettingsWindow? _settingsWindow;
    private TrayIconService? _trayIcon;
    private SystemCursorModeService? _systemCursorMode;
    private DesktopSwitchMonitor? _desktopSwitchMonitor;
    private SingleInstanceService? _singleInstance;
    private StartupRegistrationService? _startupRegistration;
    private System.Windows.Threading.DispatcherTimer? _saveTimer;
    private System.Windows.Threading.DispatcherTimer? _secureSchemeSyncTimer;
    private System.Windows.Threading.DispatcherTimer? _shellModeDebounceTimer;
    private bool _shellModeUpdatePending;
    private CursorSettings? _pendingSave;
    private System.Windows.Threading.DispatcherTimer? _diagnosticTimer;
    private string? _metricsOutputPath;
    private bool _metricsWritten;
    private bool _cursorModeEnabled = true;
    private ProtectedShellDetector.ProtectedShellHit _hit = new(false, false, 96);
    private bool _fullscreenYieldActive;
    private bool _secureDesktopActive;
    private bool _cursorModeErrorShown;
    private bool _interactiveStartup;
    private string _startupStage = "检查运行实例";
    private string? _startupFailure;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args is [LocalPointerSetup.Install or LocalPointerSetup.Remove])
        {
            // The admin process never enters the tray, updater or overlay.
            Shutdown(LocalPointerSetup.Run(e.Args[0] == LocalPointerSetup.Remove));
            return;
        }

        if (e.Args.FirstOrDefault() == CursorRecoveryGuard.Command)
        {
            Shutdown(CursorRecoveryGuard.Run(e.Args,
                session => SystemCursorModeService.RecoverOrphanedCursorScheme(session)));
            return;
        }

        if (TryRenderPresetPreview(e.Args))
        {
            return;
        }

        if (TryRunHeadlessBenchmark(e.Args))
        {
            return;
        }

        if (e.Args is ["--startup-check"])
        {
            Shutdown(StartupDiagnostics.Check());
            return;
        }

        // Attach before reading preferences. Only a manual launch should open
        // a failure dialog; helpers, tests and updater handoffs run unattended.
        _interactiveStartup = e.Args.Length == 0;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        using var incoming = UpdateHandoff.Join(e.Args);
        if (incoming is null && e.Args.FirstOrDefault() == UpdateHandoff.Command)
        {
            Shutdown(1);
            return;
        }
        _receivingUpdate = incoming is not null;
        _cursorModeEnabled = !_receivingUpdate || !e.Args.Contains("--paused");
        _singleInstance = SingleInstanceService.Acquire();
        if (!_singleInstance.IsPrimaryInstance)
        {
            var probe = e.Args.Contains("--native-cursor-probe", StringComparer.OrdinalIgnoreCase);
            if (!probe && !_receivingUpdate)
                _singleInstance.SignalPrimaryInstance();
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown(probe ? 2 : 0);
            return;
        }

        if (TryRunNativeCursorProbe(e.Args))
            return;

        _singleInstance.ListenForActivation(() =>
        {
            Dispatcher.BeginInvoke(OpenSettings);
        });

        _startupStage = "读取设置与预设";
        var source = new SettingsStore();
        string? previousStatistics = null;
        _settingsStore = source;
        if (UsesTrialProfile)
        {
            var trials = Path.Combine(Path.GetDirectoryName(source.UserSettingsPath)!, "Preview");
            var bundled = Path.Combine(AppContext.BaseDirectory, "settings.json");
#if MORPHCURSOR_PREVIEW
            var folder = "KeyHold";
#else
            var marker = Path.Combine(AppContext.BaseDirectory, "MorphCursor.preview");
            var folder = (File.Exists(marker) ? File.ReadAllText(marker).Trim() : "") switch
            {
                "ShellFeedback" => "ShellFeedback",
                "MouseTravel" => "MouseTravel",
                "InputStats" => "InputStats",
                "KeyStats" => "KeyStats",
                "MultiCaps" => "MultiCaps",
                "FreeBurst" => "FreeBurst",
                "KeyBurst" => "KeyBurst",
                "Keycaps" => "Keycaps",
                "ShapeFeedback" => "ShapeFeedback",
                "ElevatedMotion" => "ElevatedMotion",
                "LocalAccess" => "LocalAccess",
                "ShellAccess" => "ShellAccess",
                "ShellMotion" => "ShellMotion",
                "TaskbarMenu" => "TaskbarMenu",
                "ImeFallback" => "ImeFallback",
                "FinderSparkle" => "FinderSparkle",
                "FinderJelly" => "FinderJelly",
                "FinderArcs" => "FinderArcs",
                "FinderPhysics" => "FinderPhysics",
                "PointerFinder" => "PointerFinder",
                _ => "FollowMotion"
            };
#endif
            var finderTrial = Path.Combine(trials, folder, "settings.json");
            if (folder == "InputStats")
                previousStatistics = Path.Combine(trials, "KeyStats", "key-statistics.json");
            if (folder == "MouseTravel")
            {
                previousStatistics = Path.Combine(trials, "InputStats", "key-statistics.json");
                if (!File.Exists(previousStatistics))
                    previousStatistics = Path.Combine(trials, "KeyStats", "key-statistics.json");
            }
            var formerTrial = Path.Combine(trials, "FinderSparkle", "settings.json");
            if (!File.Exists(formerTrial))
                formerTrial = Path.Combine(trials, "FinderJelly", "settings.json");
            if (!File.Exists(formerTrial))
                formerTrial = Path.Combine(trials, "FinderArcs", "settings.json");
            if (!File.Exists(formerTrial))
                formerTrial = Path.Combine(trials, "FinderPhysics", "settings.json");
            if (!File.Exists(formerTrial))
                formerTrial = Path.Combine(trials, "PointerFinder", "settings.json");
            if (!File.Exists(formerTrial))
                formerTrial = Path.Combine(trials, "FollowMotion", "settings.json");
            _settingsStore = new SettingsStore(finderTrial, bundled);
            if (File.Exists(finderTrial))
                source = _settingsStore;
            else if (folder is "ElevatedMotion" or "ShapeFeedback" or "Keycaps" or "KeyBurst" or "FreeBurst" or "MultiCaps" or "KeyStats" or "InputStats" or "MouseTravel")
            {
                string[] profiles = ["LocalAccess", "ElevatedMotion", "ShapeFeedback", "Keycaps", "KeyBurst", "FreeBurst", "MultiCaps", "KeyStats", "InputStats", "MouseTravel"];
                for (int i = Array.IndexOf(profiles, folder) - 1; i >= 0; i--)
                {
                    var previous = Path.Combine(trials, profiles[i], "settings.json");
                    if (!File.Exists(previous)) continue;
                    source = new SettingsStore(previous, bundled);
                    break;
                }
            }
            else if (folder is not ("ShellMotion" or "ShellAccess" or "LocalAccess" or "ShellFeedback" or "KeyHold") && File.Exists(formerTrial) && File.GetLastWriteTimeUtc(formerTrial) >= File.GetLastWriteTimeUtc(source.UserSettingsPath))
                source = new SettingsStore(formerTrial, bundled);
        }
        _settings = ApplyCommandLineOverrides(source.Load(), e.Args);
        Localization.Current = _settings.Language;
        _presetProfiles = new PresetProfiles(_settings, source.LoadProfiles());
        _startupStage = "检查开机启动";
        _startupRegistration = new StartupRegistrationService();
        if (UsesTrialProfile)
            _settings = _settings with { AutoStart = false };
        else if (!_startupRegistration.TrySetEnabled(
                _settings.AutoStart,
                out var startupError))
        {
            Debug.WriteLine(
                $"Startup registration synchronization failed: {startupError}");
            _settings = _settings with { AutoStart = false };
        }
        _startupStage = "启动指针恢复保护";
        try
        {
            _systemCursorMode = new SystemCursorModeService(() =>
                Dispatcher.BeginInvoke(() =>
                {
                    // Do not leave a hidden or replaced cursor without a guard.
                    SafeRestoreSystemCursor();
                    Shutdown(1);
                }), incoming?.Session);
        }
        catch (Exception ex) when (CursorRecoveryGuard.IsRecoveryError(ex))
        {
            Debug.WriteLine(ex);
            if (_interactiveStartup)
                _startupFailure = StartupDiagnostics.Describe(_startupStage, ex);
            else if (!_receivingUpdate)
                System.Windows.MessageBox.Show(L("无法启动指针恢复保护。请检查权限或重启 MorphCursor。"), "MorphCursor");
            Shutdown(1);
            return;
        }
        _startupStage = "检测桌面";
        try
        {
            _desktopSwitchMonitor = new DesktopSwitchMonitor();
            _secureDesktopActive =
                _desktopSwitchMonitor.SecureDesktopActive;
            _desktopSwitchMonitor.SecureDesktopChanged +=
                OnSecureDesktopChanged;
        }
        catch (Win32Exception exception)
        {
            Debug.WriteLine(
                $"Desktop switch monitoring is unavailable: {exception.Message}");
        }
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

        _startupStage = "读取本地统计";
        _statisticsStore = new KeyStatisticsStore(_settingsStore.UserSettingsPath, previousStatistics);
        StartPointerAndTray();
        if (_cursorModeErrorShown && _receivingUpdate)
        {
            Shutdown(1);
            return;
        }
        ScheduleSettingsSave(_settings);

        if (!e.Args.Any(value => value.Equals(
                "--start-minimized",
                StringComparison.OrdinalIgnoreCase)) &&
            !e.Args.Any(value => value.StartsWith(
                "--test-duration-ms=",
                StringComparison.OrdinalIgnoreCase)))
        {
            _startupStage = "打开设置窗口";
            OpenSettings();
        }

        _startupStage = "初始化更新服务";
        ConfigureDiagnosticShutdown(e.Args);
        if (!e.Args.Any(arg => arg.StartsWith("--test-duration-ms=")))
            InitializeUpdates();
        if (incoming is not null)
        {
            _receivingUpdate = false;
            _settingsWindow?.ShowUpdatePage();
            SetUpdateStatus($"已更新至 v{GitHubUpdates.Current}");
            incoming.Confirm();
            UpdateInstalledVersion();
            ScheduleReleaseNotes();
        }
        if (_interactiveStartup)
        {
            _startupStage = "显示首帧";
            Dispatcher.InvokeAsync(() => _interactiveStartup = false,
                System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }
    }

    private void StartPointerAndTray()
    {
        if (_settings is null)
            return;
        _startupStage = "创建指针窗口";
        _overlayWindow = new OverlayWindow(_settings)
        {
            UpdateShellFrame = RenderShellFrame,
            VerifyNativeCursor = VerifyNativeCursor,
            CanAnimateShell = snapshot => CanUseUiAccess
                ? SupportsUiAccessFrame(snapshot, _settings, _hit.Dpi)
                : _systemCursorMode?.CanAnimate(snapshot) == true
        };
        if (_statisticsStore != null) _overlayWindow.SetStatistics(_statisticsStore.Counts);
        _overlayWindow.EmergencyToggleRequested +=
            (_, _) => ToggleCursorMode();
        _overlayWindow.PointerEnvironmentChanged += OnPointerEnvironmentChanged;
        _overlayWindow.SetOwnSettingsWindowHandleProvider(
            () => _settingsWindow is null
                ? nint.Zero
                : new System.Windows.Interop.WindowInteropHelper(_settingsWindow).Handle);
        if (!_cursorModeEnabled || _secureDesktopActive)
            _overlayWindow.SetPaused(true);
        _overlayWindow.Show();
        _startupStage = "初始化系统指针";
        if (!_cursorModeEnabled)
            _overlayWindow.Hide();
        UpdateNativeCursorMode();
        StartUiAccess();

        _startupStage = "创建托盘菜单";
        _trayIcon = new TrayIconService(
            openSettings: OpenSettings,
            checkUpdates: OpenUpdateCheck,
            toggleCursorMode: ToggleCursorMode,
            initialCursorModeActive: _cursorModeEnabled,
            setPreset: SetPreset,
            initialPreset: _settings.Preset,
            setLinkStyle: SetLinkStyle,
            initialLinkStyle: _settings.LinkStyle,
            setShellFallback: SetShellFallback,
            initialShellFallback: _settings.ShellCursorFallback,
            setFullscreenPause: SetFullscreenPause,
            initialFullscreenPause: _settings.PauseInFullscreen,
            setDiagnostics: SetDiagnostics,
            initialDiagnostics: _settings.ShowDiagnostics,
            initialShowTrayIcon: _settings.ShowTrayIcon,
            exitApplication: ExitApplication);
        if (_settings.CompatibilityMode) _trayIcon.UpdateSettings(_settings);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        StopUiAccess("", refresh: false);
        _notesTimer?.Stop();
        _updateTimer?.Stop();
        _updateCancellation?.Cancel();
        _secureSchemeSyncTimer?.Stop();
        _shellModeDebounceTimer?.Stop();
        FlushSettingsSave();
        WriteMetricsIfRequested();
        _desktopSwitchMonitor?.Dispose();
        SafeRestoreSystemCursor();
        try
        {
            if (!_pointerYielded) _systemCursorMode?.Dispose();
        }
        catch (Exception ex) when (CursorRecoveryGuard.IsRecoveryError(ex))
        {
            // The guard retries the on-disk backup once this process exits.
            Debug.WriteLine(ex);
        }
        _trayIcon?.Dispose();
        _statisticsStore?.Dispose();
        _singleInstance?.Dispose();
        _settingsWindow?.Close();
        _overlayWindow?.Close();
        // Never hold a dialog open while the original pointer is hidden.
        if (_startupFailure is not null)
            System.Windows.MessageBox.Show(_startupFailure, "MorphCursor", MessageBoxButton.OK, MessageBoxImage.Error);
        base.OnExit(e);
    }

    private void OpenSettings()
    {
        if (_switchingUpdate || _settings is null || _settingsStore is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }

            _settingsWindow.Show();
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(
            _settings,
            _settingsStore.UserSettingsPath,
            _overlayWindow?.IsEmergencyHotkeyRegistered == true,
            SetAutoStart,
            GetPresetSettings,
            ApplySettings);
        if (_statisticsStore != null)
            _settingsWindow.BindStatistics(_statisticsStore,
                () => _overlayWindow?.SetStatistics(_statisticsStore.Counts),
                () => _overlayWindow?.CountingKeys == true,
                () => _overlayWindow?.CountingMouse == true);
        BindUpdateControls(_settingsWindow);
        BindUiAccess(_settingsWindow);
        BindSystemCursorThemeControls(_settingsWindow);
        // The service bindings populate a few dynamic labels after the WPF
        // window has applied its initial language. Reapply once so English
        // users see those labels translated on the first open as well.
        _settingsWindow.UpdateSettings(_settings);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ToggleCursorMode()
    {
        if (_switchingUpdate || _overlayWindow is null)
        {
            return;
        }

        _cursorModeEnabled = !_cursorModeEnabled;
        if (_cursorModeEnabled)
        {
            _cursorModeErrorShown = false;
            _overlayWindow.SetPaused(_secureDesktopActive);
            _overlayWindow.Show();
            UpdateNativeCursorMode();
        }
        else
        {
            _overlayWindow.SetPaused(true);
            _overlayWindow.Hide();
            UpdateNativeCursorMode();
        }

        _trayIcon?.UpdateCursorMode(
            _cursorModeEnabled,
            showNotification: true);
    }

    private void ExitApplication()
    {
        if (_switchingUpdate) return;
        _trayIcon?.Dispose();
        _trayIcon = null;
        Shutdown();
    }

    private void SetPreset(CursorPreset preset)
    {
        var current = _settings ?? new CursorSettings();
        ApplySettings(GetPresetSettings(preset, current));
    }

    private void SetLinkStyle(LinkCursorStyle linkStyle)
    {
        ApplySettings((_settings ?? new CursorSettings()) with
        {
            LinkStyle = linkStyle
        });
    }

    private CursorSettings GetPresetSettings(CursorPreset preset) =>
        GetPresetSettings(
            preset,
            _settings ?? new CursorSettings());

    private CursorSettings GetPresetSettings(
        CursorPreset preset,
        CursorSettings current)
    {
        return _presetProfiles?.Get(preset, current)
               ?? PresetProfiles.ApplyGlobalSettings(
                   PresetCatalog.Create(preset),
                   current);
    }

    private void SetShellFallback(bool enabled)
    {
        ApplySettings((_settings ?? new MorphCursor.Core.CursorSettings()) with
        {
            ShellCursorFallback = enabled
        });
    }

    private void SetFullscreenPause(bool enabled)
    {
        ApplySettings((_settings ?? new MorphCursor.Core.CursorSettings()) with
        {
            PauseInFullscreen = enabled
        });
    }

    private void SetDiagnostics(bool visible)
    {
        ApplySettings((_settings ?? new CursorSettings()) with
        {
            ShowDiagnostics = visible
        });
    }

    private bool SetAutoStart(bool enabled)
    {
        string? error = null;
        if (_startupRegistration is not null &&
            _startupRegistration.TrySetEnabled(
                enabled,
                out error))
        {
            return true;
        }

        System.Windows.MessageBox.Show(
            _settingsWindow,
            Localization.Current == UiLanguage.English
                ? $"Could not update the startup setting.\n\n{error}"
                : $"无法修改开机启动设置。\n\n{error}",
            L("开机启动设置失败"),
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return false;
    }

    private void ApplySettings(CursorSettings settings)
    {
        if (_switchingUpdate) return;
        var refreshAccess = _settings?.HideNativeCursor != settings.HideNativeCursor ||
            _settings?.ShellCursorFallback != settings.ShellCursorFallback;
        var languageChanged = _settings?.Language != settings.Language;
        _settings = settings.Normalize();
        Localization.Current = _settings.Language;
        if (refreshAccess || languageChanged) RefreshAccessControls();
        if (languageChanged)
        {
            RefreshSystemCursorThemeControls();
            RefreshUpdateControls();
        }
        _presetProfiles?.Remember(_settings);
        _channel?.SetExcludeFromCapture(_settings.ExcludeFromCapture);
        _overlayWindow?.ApplySettings(_settings);
        UpdateNativeCursorMode(deferSecureSchemeSync: true);
        ScheduleSecureSchemeSync();

        _trayIcon?.UpdateSettings(_settings);
        if (_settingsWindow is not null &&
            !_settingsWindow.IsActive)
        {
            _settingsWindow.UpdateSettings(_settings);
        }

        ScheduleSettingsSave(_settings);
    }

    private void OnPointerEnvironmentChanged(
        ProtectedShellDetector.ProtectedShellHit hit, bool fullscreenYieldActive)
    {
        if (!_accessRetry.Waiting && _hit == hit && _fullscreenYieldActive == fullscreenYieldActive)
            return;
        _accessRetry.Reset();
        _hit = hit;
        _fullscreenYieldActive = fullscreenYieldActive;
        // On native entry install the visible cursor before hiding WPF. On
        // exit keep that one cursor through any transient desktop hits.
        var holdNative = ShouldHoldNativeShell(_settings, hit, fullscreenYieldActive,
            _systemCursorMode?.ShowingShellTheme == true, _usingUiAccess || _channel?.Active == true);
        if (_overlayWindow != null) _overlayWindow.HoldNativeShell = holdNative;
        if (CanUseUiAccess || holdNative) QueueNativeCursorModeUpdate();
        else UpdateNativeCursorMode();
    }

    // A running helper may be blocked, occluded or unable to draw this
    // surface. Hold the actual native fallback across a transient desktop
    // sample, but never compete with a submitted or acknowledged helper.
    internal static bool ShouldHoldNativeShell(CursorSettings? settings,
        ProtectedShellDetector.ProtectedShellHit hit, bool yielding, bool nativeVisible, bool helperActive) =>
        nativeVisible && !helperActive && !hit.CanSendFrames && !hit.StaticOnly && !yielding &&
        settings is { ShellCursorFallback: true, HideNativeCursor: true };

    // Popup child windows can report a short-lived desktop hit while a shell
    // menu is being composed. Coalesce those transitions so SetSystemCursor
    // does not reload the whole scheme for every boundary crossing.
    private void QueueNativeCursorModeUpdate()
    {
        _shellModeUpdatePending = true;
        if (_shellModeDebounceTimer == null)
        {
            _shellModeDebounceTimer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(70)
            };
            _shellModeDebounceTimer.Tick += ShellModeDebounceTimer_OnTick;
        }
        _shellModeDebounceTimer.Stop();
        _shellModeDebounceTimer.Start();
    }

    private void ShellModeDebounceTimer_OnTick(object? sender, EventArgs e)
    {
        _shellModeDebounceTimer?.Stop();
        if (_shellModeUpdatePending) UpdateNativeCursorMode();
    }

    private void OnSecureDesktopChanged(bool secureDesktopActive)
    {
        Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Send,
            () =>
            {
                if (_secureDesktopActive == secureDesktopActive)
                {
                    return;
                }

                _secureDesktopActive = secureDesktopActive;
                _overlayWindow?.SetPaused(secureDesktopActive || !_cursorModeEnabled);
                UpdateNativeCursorMode();
            });
    }

    private void CancelShellModeUpdate()
    {
        if (!_shellModeUpdatePending) return;
        _shellModeDebounceTimer?.Stop();
        _shellModeUpdatePending = false;
        if (_overlayWindow is { HoldNativeShell: true } overlay)
        {
            overlay.HoldNativeShell = false;
            overlay.RefreshShell();
        }
    }

    private void VerifyNativeCursor(CursorSnapshot snapshot, bool drawingOverlay)
    {
        if (_pointerYielded || _secureDesktopActive || !_cursorModeEnabled || _fullscreenYieldActive ||
            _settings?.HideNativeCursor != true || _hit.StaticOnly || _hit.UseOriginalCursor) return;
        // During a handoff the native image is the only guaranteed pointer
        // until our helper has actually acknowledged a visible frame.
        if (!drawingOverlay && !(_usingUiAccess && CanUseUiAccess && _channel?.Presented == true)) return;
        try { _systemCursorMode?.VerifyHidden(snapshot); }
        catch (Exception exception) when (CursorRecoveryGuard.IsRecoveryError(exception))
        {
            HandleCursorModeError(exception);
        }
    }

    private void UpdateNativeCursorMode(bool deferSecureSchemeSync = false)
    {
        if (_pointerYielded || _settings is null || _systemCursorMode is null)
        {
            return;
        }

        try
        {
            CancelShellModeUpdate();
            if (SyncAccessFrame() == PointerFrameState.Pending) return;
            if (_hit.UseOriginalCursor || !_settings.HideNativeCursor || (!_cursorModeEnabled && _cursorModeErrorShown))
            {
                _systemCursorMode.Restore();
            }
            else if (!_usingUiAccess && CursorVisibilityPolicy.ShouldUseStaticTheme(
                _settings, _cursorModeEnabled, _secureDesktopActive, _hit.IsProtected,
                _hit.IsElevated, _fullscreenYieldActive, _hit.StaticOnly))
            {
                _systemCursorMode.ApplyShellTheme(_settings,
                    _secureDesktopActive ? NativeMethods.GetDpiForSystem() : _hit.Dpi,
                    CursorVisibilityPolicy.ShouldAnimateShell(_settings, _cursorModeEnabled,
                        _secureDesktopActive, _hit.IsProtected,
                        _hit.IsElevated, _fullscreenYieldActive, _hit.StaticOnly));
            }
            else
            {
                _systemCursorMode.ApplyHidden(_settings, deferSecureSchemeSync: deferSecureSchemeSync);
            }
        }
        catch (Exception exception) when (CursorRecoveryGuard.IsRecoveryError(exception))
        {
            HandleCursorModeError(exception);
        }
    }

    private void HandleCursorModeError(Exception exception)
    {
        Debug.WriteLine(
            $"System cursor mode change failed: {exception.Message}");
        EndAccessFrame();
        SafeRestoreSystemCursor();
        _cursorModeEnabled = false;
        _overlayWindow?.SetPaused(true);
        _overlayWindow?.Hide();
        _trayIcon?.UpdateCursorMode(
            active: false,
            showNotification: false);

        if (!_cursorModeErrorShown)
        {
            _cursorModeErrorShown = true;
            if (_receivingUpdate) return;
            System.Windows.MessageBox.Show(
                L("MorphCursor 无法安全切换指针，已停止动画并尝试恢复 Windows 指针。\n\n你仍可以从托盘打开设置或退出程序。"),
                L("MorphCursor 安全恢复"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void ScheduleSecureSchemeSync()
    {
        _secureSchemeSyncTimer ??= new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _secureSchemeSyncTimer.Tick -= SecureSchemeSyncTimer_OnTick;
        _secureSchemeSyncTimer.Tick += SecureSchemeSyncTimer_OnTick;
        _secureSchemeSyncTimer.Stop();
        _secureSchemeSyncTimer.Start();
    }

    private void SecureSchemeSyncTimer_OnTick(object? sender, EventArgs e)
    {
        _secureSchemeSyncTimer?.Stop();
        if (_settings is null ||
            _systemCursorMode is null ||
            !_cursorModeEnabled ||
            !_settings.HideNativeCursor ||
            _secureDesktopActive ||
            _hit.IsElevated || _hit.StaticOnly ||
            (_settings.ShellCursorFallback && _hit.IsProtected) ||
            (_settings.PauseInFullscreen && _fullscreenYieldActive))
        {
            return;
        }

        try
        {
            _systemCursorMode.SyncSecureDesktopScheme(_settings);
        }
        catch (Exception exception) when (CursorRecoveryGuard.IsRecoveryError(exception))
        {
            Debug.WriteLine($"Secure scheme sync failed: {exception.Message}");
            SafeRestoreSystemCursor();
            Shutdown(1);
        }
    }

    private void SafeRestoreSystemCursor()
    {
        try
        {
            if (!_pointerYielded) _systemCursorMode?.Restore();
        }
        catch (Exception exception) when (CursorRecoveryGuard.IsRecoveryError(exception))
        {
            Debug.WriteLine(
                $"System cursor restore failed: {exception.Message}");
        }
    }

    private void OnDispatcherUnhandledException(
        object sender,
        System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        SafeRestoreSystemCursor();
        if (!_interactiveStartup) return;
        _interactiveStartup = false;
        _startupFailure = StartupDiagnostics.Describe(_startupStage, e.Exception);
        _pendingSave = null;
        e.Handled = true;
        Shutdown(1);
    }

    private void OnUnhandledException(
        object? sender,
        UnhandledExceptionEventArgs e)
    {
        SafeRestoreSystemCursor();
    }

    private void OnProcessExit(object? sender, EventArgs e)
    {
        SafeRestoreSystemCursor();
    }

    private void ScheduleSettingsSave(CursorSettings settings)
    {
        _pendingSave = settings;
        _saveTimer ??= new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _saveTimer.Tick -= SaveTimer_OnTick;
        _saveTimer.Tick += SaveTimer_OnTick;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveTimer_OnTick(object? sender, EventArgs e)
    {
        _saveTimer?.Stop();
        FlushSettingsSave();
    }

    private void FlushSettingsSave()
    {
        _saveTimer?.Stop();
        if (_pendingSave is null || _settingsStore is null)
        {
            return;
        }

        try
        {
            _settingsStore.Save(_pendingSave);
            if (_presetProfiles is not null)
            {
                _settingsStore.SaveProfiles(
                    _presetProfiles.Snapshot());
            }
            _pendingSave = null;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Settings save failed: {exception.Message}");
        }
    }

    private void ConfigureDiagnosticShutdown(string[] arguments)
    {
        const string prefix = "--test-duration-ms=";
        const string metricsPrefix = "--metrics-output=";
        _metricsOutputPath = arguments.FirstOrDefault(
            value => value.StartsWith(
                metricsPrefix,
                StringComparison.OrdinalIgnoreCase))?[metricsPrefix.Length..];

        var durationArgument = arguments.FirstOrDefault(
            value => value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        if (durationArgument is null ||
            !int.TryParse(durationArgument[prefix.Length..], out var milliseconds))
        {
            return;
        }

        _diagnosticTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(Math.Clamp(milliseconds, 250, 120_000))
        };
        _diagnosticTimer.Tick += (_, _) =>
        {
            _diagnosticTimer.Stop();
            WriteMetricsIfRequested();
            Shutdown();
        };
        _diagnosticTimer.Start();
    }

    private static CursorSettings ApplyCommandLineOverrides(
        CursorSettings settings,
        string[] arguments)
    {
        const string presetPrefix = "--preset=";
        var presetArgument = arguments.FirstOrDefault(
            value => value.StartsWith(
                presetPrefix,
                StringComparison.OrdinalIgnoreCase));
        if (presetArgument is not null &&
            Enum.TryParse<CursorPreset>(
                presetArgument[presetPrefix.Length..],
                ignoreCase: true,
                out var preset))
        {
            settings = PresetCatalog.Create(preset) with
            {
                LinkStyle = settings.LinkStyle,
                WheelPullEnabled = settings.WheelPullEnabled,
                KeyPulseEnabled = settings.KeyPulseEnabled,
                ShowKeyLetters = settings.ShowKeyLetters,
                KeyEffect = settings.KeyEffect,
                KeycapSize = settings.KeycapSize,
                KeyGlyphSize = settings.KeyGlyphSize,
                CompatibilityMode = settings.CompatibilityMode,
                ExcludedApps = settings.ExcludedApps,
                HideNativeCursor = settings.HideNativeCursor,
                ShellCursorFallback = settings.ShellCursorFallback,
                ShellCursorAnimation = settings.ShellCursorAnimation,
                AutoStart = settings.AutoStart,
                ShowDiagnostics = settings.ShowDiagnostics
            };
        }

        if (arguments.Any(value => value.Equals(
                "--show-diagnostics",
                StringComparison.OrdinalIgnoreCase)))
        {
            settings = settings with { ShowDiagnostics = true };
        }

        return settings.Normalize();
    }

    private void WriteMetricsIfRequested()
    {
        if (_metricsWritten ||
            string.IsNullOrWhiteSpace(_metricsOutputPath) ||
            _overlayWindow is null)
        {
            return;
        }

        var outputPath = Path.GetFullPath(_metricsOutputPath);
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var renderer = _overlayWindow.GetMetrics();
        using var process = Process.GetCurrentProcess();
        var payload = new
        {
            renderer.Renderer,
            renderer.RenderedFrames,
            renderer.ElapsedSeconds,
            renderer.EffectiveFramesPerSecond,
            renderer.AverageUpdateMilliseconds,
            renderer.ConfiguredRefreshRate,
            CpuMilliseconds = process.TotalProcessorTime.TotalMilliseconds,
            WorkingSetBytes = process.WorkingSet64,
            CursorModeEnabled = _cursorModeEnabled,
            EmergencyHotkeyRegistered =
                _overlayWindow.IsEmergencyHotkeyRegistered,
            SystemCursorMode = _systemCursorMode?.CurrentMode,
            Settings = _settings
        };

        File.WriteAllText(
            outputPath,
            JsonSerializer.Serialize(payload, new JsonSerializerOptions
            {
                WriteIndented = true
            }));
        _metricsWritten = true;
    }

    private bool TryRunHeadlessBenchmark(string[] arguments)
    {
        if (!arguments.Any(value => value.Equals(
                "--headless-benchmark",
                StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        const string metricsPrefix = "--metrics-output=";
        var outputArgument = arguments.FirstOrDefault(
            value => value.StartsWith(
                metricsPrefix,
                StringComparison.OrdinalIgnoreCase));
        var report = HeadlessRenderBenchmark.Run();

        if (outputArgument is not null)
        {
            var outputPath = Path.GetFullPath(
                outputArgument[metricsPrefix.Length..]);
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(
                outputPath,
                JsonSerializer.Serialize(report, new JsonSerializerOptions
                {
                    WriteIndented = true
                }));
        }

        Shutdown(report.Passed ? 0 : 1);
        return true;
    }

    private bool TryRenderPresetPreview(string[] arguments)
    {
        const string prefix = "--render-preset-preview=";
        var outputArgument = arguments.FirstOrDefault(
            value => value.StartsWith(
                prefix,
                StringComparison.OrdinalIgnoreCase));
        if (outputArgument is null)
        {
            return false;
        }

        var outputPath = Path.GetFullPath(
            outputArgument[prefix.Length..]);
        PresetPreviewRenderer.Save(outputPath);
        Shutdown(0);
        return true;
    }

    private bool TryRunNativeCursorProbe(string[] arguments)
    {
        if (!arguments.Any(value => value.Equals(
                "--native-cursor-probe",
                StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        try
        {
            using var desktopMonitor = new DesktopSwitchMonitor();
            if (desktopMonitor.SecureDesktopActive)
            {
                throw new Win32Exception(
                    "The interactive Default desktop was not detected.");
            }

            using var service = new SystemCursorModeService();
            foreach (var preset in Enum.GetValues<CursorPreset>())
            {
                var settings = PresetCatalog.Create(preset);
                service.ApplyHidden(settings);
                service.ApplyShellTheme(settings with { CursorSize = 0.5 });
                service.ApplyShellTheme(settings);
                service.ApplyShellTheme(settings with { CursorSize = 3 });
            }

            service.Restore();
            Shutdown(0);
        }
        catch (Exception exception) when (CursorRecoveryGuard.IsRecoveryError(exception))
        {
            Debug.WriteLine(
                $"Native cursor probe failed: {exception.Message}");
            Shutdown(1);
        }

        return true;
    }
}

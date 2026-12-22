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
    private CursorSettings? _pendingSave;
    private System.Windows.Threading.DispatcherTimer? _diagnosticTimer;
    private string? _metricsOutputPath;
    private bool _metricsWritten;
    private bool _cursorModeEnabled = true;
    private bool _pointerOverProtectedShell;
    private bool _pointerOverElevatedWindow;
    private bool _fullscreenYieldActive;
    private bool _secureDesktopActive;
    private uint _protectedShellDpi = 96;
    private bool _cursorModeErrorShown;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (TryRunNativeCursorProbe(e.Args))
        {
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

        _singleInstance = SingleInstanceService.Acquire();
        if (!_singleInstance.IsPrimaryInstance)
        {
            _singleInstance.SignalPrimaryInstance();
            _singleInstance.Dispose();
            _singleInstance = null;
            Shutdown(0);
            return;
        }

        _singleInstance.ListenForActivation(() =>
        {
            Dispatcher.BeginInvoke(OpenSettings);
        });

        var source = new SettingsStore();
#if MORPHCURSOR_PREVIEW
        // Inherit the most recent trial once, without writing its settings.
        var trials = Path.Combine(Path.GetDirectoryName(source.UserSettingsPath)!, "Preview");
        var bundled = Path.Combine(AppContext.BaseDirectory, "settings.json");
        _settingsStore = new SettingsStore(Path.Combine(trials, "ButtonMotion", "settings.json"), bundled);
        source = _settingsStore;
        if (!File.Exists(source.UserSettingsPath))
        {
            foreach (var folder in new[] { "CornerMotion", "OpposedTilt", "ShapeRebound", "Rebound", "Warm" })
            {
                var path = Path.Combine(trials, folder, "settings.json");
                if (!File.Exists(path))
                    continue;

                source = new SettingsStore(path, bundled);
                break;
            }
        }
#else
        _settingsStore = source;
#endif
        _settings = ApplyCommandLineOverrides(source.Load(), e.Args);
        _presetProfiles = new PresetProfiles(_settings, source.LoadProfiles());
        _startupRegistration = new StartupRegistrationService();
#if MORPHCURSOR_PREVIEW
        _settings = _settings with { AutoStart = false };
#else
        if (!_startupRegistration.TrySetEnabled(
                _settings.AutoStart,
                out var startupError))
        {
            Debug.WriteLine(
                $"Startup registration synchronization failed: {startupError}");
            _settings = _settings with { AutoStart = false };
        }
#endif
        _systemCursorMode = new SystemCursorModeService();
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
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.ProcessExit += OnProcessExit;

        _overlayWindow = new OverlayWindow(_settings);
        _overlayWindow.EmergencyToggleRequested +=
            (_, _) => ToggleCursorMode();
        _overlayWindow.ProtectedShellChanged +=
            OnProtectedShellChanged;
        _overlayWindow.FullscreenYieldChanged +=
            OnFullscreenYieldChanged;
        _overlayWindow.SetOwnSettingsWindowHandleProvider(
            () => _settingsWindow is null
                ? nint.Zero
                : new System.Windows.Interop.WindowInteropHelper(_settingsWindow).Handle);
        _overlayWindow.Show();
        UpdateNativeCursorMode();

        _trayIcon = new TrayIconService(
            openSettings: OpenSettings,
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
            exitApplication: ExitApplication);
        ScheduleSettingsSave(_settings);

        if (!e.Args.Any(value => value.Equals(
                "--start-minimized",
                StringComparison.OrdinalIgnoreCase)) &&
            !e.Args.Any(value => value.StartsWith(
                "--test-duration-ms=",
                StringComparison.OrdinalIgnoreCase)))
        {
            OpenSettings();
        }

        ConfigureDiagnosticShutdown(e.Args);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _secureSchemeSyncTimer?.Stop();
        FlushSettingsSave();
        WriteMetricsIfRequested();
        _desktopSwitchMonitor?.Dispose();
        SafeRestoreSystemCursor();
        _systemCursorMode?.Dispose();
        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        _settingsWindow?.Close();
        _overlayWindow?.Close();
        base.OnExit(e);
    }

    private void OpenSettings()
    {
        if (_settings is null || _settingsStore is null)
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
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ToggleCursorMode()
    {
        if (_overlayWindow is null)
        {
            return;
        }

        _cursorModeEnabled = !_cursorModeEnabled;
        if (_cursorModeEnabled)
        {
            _overlayWindow.SetPaused(false);
            _overlayWindow.Show();
            UpdateNativeCursorMode();
        }
        else
        {
            _overlayWindow.SetPaused(true);
            _overlayWindow.Hide();
            SafeRestoreSystemCursor();
        }

        _trayIcon?.UpdateCursorMode(
            _cursorModeEnabled,
            showNotification: true);
    }

    private void ExitApplication()
    {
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
            $"无法修改开机启动设置。\n\n{error}",
            "开机启动设置失败",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return false;
    }

    private void ApplySettings(CursorSettings settings)
    {
        _settings = settings.Normalize();
        _presetProfiles?.Remember(_settings);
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

    private void OnProtectedShellChanged(
        bool isProtectedShell,
        bool isElevatedWindow,
        uint dpi)
    {
        _pointerOverProtectedShell = isProtectedShell;
        _pointerOverElevatedWindow = isElevatedWindow;
        _protectedShellDpi = dpi;
        UpdateNativeCursorMode();
    }

    private void OnFullscreenYieldChanged(bool fullscreenYieldActive)
    {
        if (_fullscreenYieldActive == fullscreenYieldActive)
        {
            return;
        }

        _fullscreenYieldActive = fullscreenYieldActive;
        UpdateNativeCursorMode();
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
                UpdateNativeCursorMode();
            });
    }

    private void UpdateNativeCursorMode(bool deferSecureSchemeSync = false)
    {
        if (_settings is null || _systemCursorMode is null)
        {
            return;
        }

        try
        {
            if (!_cursorModeEnabled)
            {
                _systemCursorMode.Restore();
            }
            else if (_settings.PauseInFullscreen && _fullscreenYieldActive)
            {
                _systemCursorMode.Restore();
            }
            else if (_settings.HideNativeCursor)
            {
                if (_secureDesktopActive)
                {
                    _systemCursorMode.ApplyShellTheme(
                        _settings,
                        NativeMethods.GetDpiForSystem());
                }
                else if (_pointerOverElevatedWindow ||
                         (_settings.ShellCursorFallback &&
                          _pointerOverProtectedShell))
                {
                    _systemCursorMode.ApplyShellTheme(
                        _settings,
                        _protectedShellDpi);
                }
                else
                {
                    _systemCursorMode.ApplyHidden(
                        _settings,
                        deferSecureSchemeSync: deferSecureSchemeSync);
                }
            }
            else
            {
                _systemCursorMode.Restore();
            }
        }
        catch (Win32Exception exception)
        {
            Debug.WriteLine(
                $"System cursor mode change failed: {exception.Message}");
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
                System.Windows.MessageBox.Show(
                    "MorphCursor 无法安全隐藏系统指针，已自动恢复 Windows 指针。"
                    + "\n\n你仍可以从托盘打开设置或退出程序。",
                    "MorphCursor 安全恢复",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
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
            _pointerOverElevatedWindow ||
            (_settings.ShellCursorFallback && _pointerOverProtectedShell) ||
            (_settings.PauseInFullscreen && _fullscreenYieldActive))
        {
            return;
        }

        try
        {
            _systemCursorMode.SyncSecureDesktopScheme(_settings);
        }
        catch (Win32Exception exception)
        {
            Debug.WriteLine($"Secure scheme sync failed: {exception.Message}");
        }
    }

    private void SafeRestoreSystemCursor()
    {
        try
        {
            _systemCursorMode?.Restore();
        }
        catch (Win32Exception exception)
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
                HideNativeCursor = settings.HideNativeCursor,
                ShellCursorFallback = settings.ShellCursorFallback,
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
        catch (Win32Exception exception)
        {
            Debug.WriteLine(
                $"Native cursor probe failed: {exception.Message}");
            Shutdown(1);
        }

        return true;
    }
}

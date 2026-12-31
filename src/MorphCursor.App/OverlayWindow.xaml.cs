using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using MorphCursor.App.Cursor;
using MorphCursor.App.Interop;
using MorphCursor.App.Rendering;
using MorphCursor.App.Services;
using MorphCursor.Core;
using Point = System.Windows.Point;

namespace MorphCursor.App;

public partial class OverlayWindow : Window
{
    private const int EmergencyHotkeyId = 0x4D43;
    private const double OverlaySize = 256;
    private const double CursorAnchor = OverlaySize / 2;
    private const int IdleTimerPeriodMs = 16;

    private CursorSettings _settings;
    private readonly CursorTracker _tracker = new();
    private readonly SpringMotion _motion = new();
    private readonly PointerFinder _finder = new();
    private readonly FinderInterrupt _interrupt = new();
    private KeyStatistics? _statistics;
    private bool _statisticsAllowed;
    internal bool CountingKeys => _interrupt.Counting;
    internal bool CountingMouse => _interrupt.CountingMouse;
    private readonly InputFeedback _feedback = new();
    private readonly KeyboardLayers _keyboardLayers = new();
    private bool _keyboardLayerUnavailable;
    private bool _feedbackAllowed;
    private bool _interruptPending;

    private bool _fullscreenDetected;
    private CursorExclusions _exclusions;
    private long _lastExclusionCheck;
    private bool _excluded;
    private readonly FramePacer _framePacer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private System.Threading.Timer? _renderTimer;
    private Func<nint>? _ownSettingsWindowHandleProvider;

    private long _renderLoopStartTicks;
    private long _lastRenderTicks;
    private long _lastTopmostTicks;
    private nint _dpiMonitor;
    private long _dpiExpires;
    private (double X, double Y) _monitorScale;
    private long _lastProtectedShellCheckTicks;
    private long _lastCursorCheckTicks;
    private long _lastFullscreenCheckTicks;
    private long _settledSinceTicks;
    private long _renderedFrames;
    private long _totalUpdateTicks;
    private double _smoothedFrameMilliseconds;
    private double _lastUpdateMilliseconds;
    private nint _windowHandle;
    private HwndSource? _windowSource;

    private ProtectedShellDetector.ProtectedShellHit _hit = new(false, false, 96);
    private volatile bool _altTabHeld;
    private volatile nint _foreground;
    private bool _resetFollowOnResume = true;
    private volatile bool _fullscreenYieldActive;
    private bool _highResolutionTimerActive;
    private int _renderCallbackPending;
    private volatile bool _isClosing;
    private readonly Action _renderAction;
    private volatile bool _isPaused;
    private volatile bool _isIdle;
    private volatile bool _wakeJustTriggered;

    private CursorSnapshot _lastSnapshot;
    private volatile bool _hasLastSnapshot;
    private bool _previousLeftDown;
    private bool _previousRightDown;
    private bool _previousMiddleDown;

    private int _lastOverlayX = int.MinValue;
    private int _lastOverlayY = int.MinValue;
    private int _lastOverlayWidth = -1;
    private int _lastOverlayHeight = -1;

    public event EventHandler? EmergencyToggleRequested;

    internal event Action<ProtectedShellDetector.ProtectedShellHit, bool>? PointerEnvironmentChanged;

    internal Func<CursorSnapshot, long, float, FinderFrame, bool>? UpdateShellFrame { get; init; }
    internal Func<CursorSnapshot, bool>? CanAnimateShell { get; init; }
    internal bool HoldNativeShell { get; set; }
    internal Action<CursorSnapshot, bool>? VerifyNativeCursor { get; init; }

    public bool IsEmergencyHotkeyRegistered { get; private set; }

    public OverlayWindow(CursorSettings settings)
    {
        _settings = settings;
        _exclusions = new(settings.ExcludedApps);
        _renderAction = RunQueuedFrame;
        _interrupt.CanCount = () => KeycapPrivacy.CanShowLetters(NativeMethods.GetForegroundWindow());
        _interrupt.RelativeMotion = new MouseDpiMonitor(Dispatcher).Move;
        InitializeComponent();

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = OverlaySize;
        Height = OverlaySize;

        Surface.Configure(settings);
        _keyboardLayers.SetExcludeFromCapture(settings.ExcludeFromCapture);
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    internal void SetOwnSettingsWindowHandleProvider(Func<nint> provider)
    {
        _ownSettingsWindowHandleProvider = provider;
    }

    public void ApplySettings(CursorSettings settings)
    {
        if (!settings.KeyPulseEnabled || settings.ShowKeyLetters != _settings.ShowKeyLetters ||
            settings.KeyEffect != _settings.KeyEffect || settings.KeyHoldMode != _settings.KeyHoldMode)
        {
            _feedback.ClearKeycap();
            _keyboardLayers.Dispose();
            _keyboardLayerUnavailable = false;
        }
        if (_settings.ExcludedApps != settings.ExcludedApps)
        {
            _exclusions = new(settings.ExcludedApps);
            _lastExclusionCheck = 0;
            _excluded = false;
        }
        var captureChanged = _settings.ExcludeFromCapture != settings.ExcludeFromCapture;
        _settings = settings.Normalize();
        if (captureChanged)
        {
            ApplyCaptureAffinity();
            _keyboardLayers.SetExcludeFromCapture(_settings.ExcludeFromCapture);
        }
        Surface.ApplySettings(_settings);
        _lastFullscreenCheckTicks = _lastProtectedShellCheckTicks = -Stopwatch.Frequency;

        WakeFromIdle();
    }

    public void SetDiagnostics(bool visible)
    {
        _settings = _settings with { ShowDiagnostics = visible };
        Surface.SetDiagnostics(visible);
        WakeFromIdle();
    }

    private void StopFinder(bool keepFeedback = false)
    {
        if (!keepFeedback)
        {
            _feedbackAllowed = false;
            _statisticsAllowed = false;
            _feedback.Reset();
            _keyboardLayers.Clear();
        }
        _interruptPending = false;
        _finder.Reset();
        UpdateInputRegistration();
    }

    internal void SetStatistics(KeyStatistics counts)
    {
        _statistics = counts;
        UpdateInputRegistration();
    }

    private void UpdateInputRegistration()
    {
        var finding = _finder.Frame.Active && !_finder.Frame.Retracting;
        _interrupt.Listen(_windowHandle,
            mouse: finding || (_feedbackAllowed && _settings.WheelPullEnabled),
            keyboard: finding || ((_feedbackAllowed || _feedback.HasHeld) && _settings.KeyPulseEnabled),
            statistics: _statisticsAllowed && !_isPaused && !_isClosing ? _statistics : null);
    }

    internal void SetPaused(bool paused)
    {
        if (_isPaused == paused)
        {
            return;
        }

        _isPaused = paused;
        if (paused)
        {
            _altTabHeld = false;
            _resetFollowOnResume = true;
            _isIdle = true;
            _settledSinceTicks = 0;
            lock (_framePacer)
                _renderTimer?.Change(System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
            SetHighResolutionTimer(false);
            StopFinder();
            Surface.SetVisible(false);
            return;
        }

        _hasLastSnapshot = false;
        _lastOverlayX = int.MinValue;
        _lastRenderTicks = 0;
        _isIdle = false;
        _wakeJustTriggered = true;
        SetHighResolutionTimer(true);
        StartActiveTimer();
    }

    internal RendererMetrics GetMetrics()
    {
        var elapsedTicks = _renderLoopStartTicks == 0
            ? _clock.ElapsedTicks
            : _clock.ElapsedTicks - _renderLoopStartTicks;
        var elapsedSeconds = Math.Max(
            elapsedTicks / (double)Stopwatch.Frequency,
            0.001);
        var averageUpdateMilliseconds = _renderedFrames == 0
            ? 0
            : _totalUpdateTicks * 1_000d
              / Stopwatch.Frequency
              / _renderedFrames;

        return new RendererMetrics(
            "WPF compact layered renderer / adaptive idle-aware loop",
            _renderedFrames,
            elapsedSeconds,
            _renderedFrames / elapsedSeconds,
            averageUpdateMilliseconds,
            _settings.EffectiveRefreshRate);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        _windowHandle = handle;
        _windowSource = HwndSource.FromHwnd(handle);
        _windowSource.AddHook(WindowMessageHook);
        var extendedStyle = NativeMethods.GetWindowLongPtr(
            handle,
            NativeMethods.GwlExStyle);

        extendedStyle |= NativeMethods.WsExTransparent
                         | NativeMethods.WsExLayered
                         | NativeMethods.WsExNoActivate
                         | NativeMethods.WsExToolWindow;

        NativeMethods.SetWindowLongPtr(
            handle,
            NativeMethods.GwlExStyle,
            extendedStyle);
        ApplyCaptureAffinity();

        IsEmergencyHotkeyRegistered = NativeMethods.RegisterHotKey(
            handle,
            EmergencyHotkeyId,
            NativeMethods.ModControl
            | NativeMethods.ModAlt
            | NativeMethods.ModNoRepeat,
            NativeMethods.VkM);
        EnsureTopmost();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_renderTimer != null || _isClosing) return;
        _renderLoopStartTicks = _clock.ElapsedTicks;
        if (!_isPaused)
        {
            SetHighResolutionTimer(true);
        }

        _renderTimer = new System.Threading.Timer(QueueRenderFrame);
        if (!_isPaused) StartActiveTimer();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _isClosing = true;
        StopFinder();
        _keyboardLayers.Dispose();
        lock (_framePacer)
        {
            _renderTimer?.Dispose();
            _renderTimer = null;
        }
        SetHighResolutionTimer(false);
        if (IsEmergencyHotkeyRegistered &&
            _windowHandle != nint.Zero)
        {
            NativeMethods.UnregisterHotKey(
                _windowHandle,
                EmergencyHotkeyId);
        }

        _windowSource?.RemoveHook(WindowMessageHook);
        _windowSource = null;
        IsEmergencyHotkeyRegistered = false;
    }

    private void SetHighResolutionTimer(bool enabled)
    {
        if (enabled == _highResolutionTimerActive)
        {
            return;
        }

        if (enabled)
        {
            _highResolutionTimerActive =
                NativeMethods.timeBeginPeriod(1) == 0;
        }
        else
        {
            NativeMethods.timeEndPeriod(1);
            _highResolutionTimerActive = false;
        }
    }

    internal void RefreshShell()
    {
        _hasLastSnapshot = false;
        WakeFromIdle();
    }

    private void WakeFromIdle()
    {
        lock (_framePacer)
        {
            if (_isPaused || _isClosing || !_isIdle) return;
            _isIdle = false;
            _wakeJustTriggered = true;
            _settledSinceTicks = 0;
            SetHighResolutionTimer(true);
            StartActiveTimer();
        }
    }

    private void StartActiveTimer()
    {
        lock (_framePacer)
        {
            if (_isPaused || _isIdle || _isClosing) return;
            _framePacer.Reset();
            _renderTimer?.Change(0, System.Threading.Timeout.Infinite);
        }
    }

    // The task switcher can cover the screen without changing the window
    // beneath a stationary pointer. Hold fallback until Alt is released.
    private bool AltTabHeld() =>
        NativeMethods.GetAsyncKeyState(NativeMethods.VkMenu) < 0 &&
        (_altTabHeld || NativeMethods.GetAsyncKeyState(NativeMethods.VkTab) < 0);

    private void QueueRenderFrame(object? state)
    {
        if (_isClosing || _isPaused)
        {
            return;
        }

        var now = _clock.ElapsedTicks;
        if (_isIdle)
        {
            // While yielding, motion does not require an animation frame.
            // Still detect a focus change immediately and recheck window size
            // on the normal fullscreen cadence, even without pointer motion.
            if (_fullscreenYieldActive && NativeMethods.GetForegroundWindow() == _foreground &&
                AltTabHeld() == _altTabHeld)
            {
                if (now - _lastFullscreenCheckTicks < Stopwatch.Frequency / 10) return;
            }
            else if (_tracker.TryGetSnapshot(out var probe, _settings.CompatibilityMode))
            {
                var inputChanged =
                    AltTabHeld() != _altTabHeld ||
                    NativeMethods.GetForegroundWindow() != _foreground ||
                    !_hasLastSnapshot ||
                    !SnapshotsEqual(probe, _lastSnapshot);
                var periodicEnvCheckDue =
                    now - _lastProtectedShellCheckTicks >= Stopwatch.Frequency / 4;
                if (!inputChanged && !periodicEnvCheckDue)
                {
                    return;
                }

                if (inputChanged)
                {
                    WakeFromIdle();
                    return; // StartActiveTimer queues an immediate first frame.
                }
            }
            else if (!_hasLastSnapshot)
            {
                // No access to the input desktop. Keep probing at idle rate
                // without dispatching repeated hides until the cursor returns.
                return;
            }
        }
        else
        {
            lock (_framePacer)
            {
                if (_isIdle || _isPaused || _isClosing) return;
                var due = _framePacer.ShouldRender(_clock.ElapsedTicks, Stopwatch.Frequency,
                    _settings.EffectiveRefreshRate);
                _renderTimer?.Change(_framePacer.NextDelayMilliseconds(Stopwatch.Frequency),
                    System.Threading.Timeout.Infinite);
                if (!due) return;
            }
        }

        if (Interlocked.CompareExchange(
                ref _renderCallbackPending,
                1,
                0) != 0)
        {
            return;
        }

        try
        {
            Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Send,
                _renderAction);
        }
        catch (InvalidOperationException)
        {
            Interlocked.Exchange(ref _renderCallbackPending, 0);
        }
    }

    private void RunQueuedFrame()
    {
        try { RenderFrame(); }
        finally { Interlocked.Exchange(ref _renderCallbackPending, 0); }
    }

    private void RenderFrame()
    {
        if (_isClosing || _isPaused)
        {
            return;
        }

        var now = _clock.ElapsedTicks;
        var elapsed = _lastRenderTicks == 0 ? 1d / _settings.EffectiveRefreshRate
            : (now - _lastRenderTicks) / (double)Stopwatch.Frequency;
        float deltaSeconds;
        if (_lastRenderTicks == 0 || _wakeJustTriggered)
        {
            deltaSeconds = 1f / _settings.EffectiveRefreshRate;
            _wakeJustTriggered = false;
        }
        else
        {
            deltaSeconds = (float)(now - _lastRenderTicks) / Stopwatch.Frequency;
        }

        _lastRenderTicks = now;
        var frameMilliseconds = deltaSeconds * 1_000d;
        _smoothedFrameMilliseconds = _smoothedFrameMilliseconds == 0
            ? frameMilliseconds
            : _smoothedFrameMilliseconds * 0.9 + frameMilliseconds * 0.1;
        var frameStart = Stopwatch.GetTimestamp();

        if (!_tracker.TryGetSnapshot(out var snapshot, _settings.CompatibilityMode))
        {
            if (_fullscreenYieldActive) _lastFullscreenCheckTicks = now;
            if (_hit.CanSendFrames || HoldNativeShell)
                UpdateShellFrame?.Invoke(default, now, deltaSeconds, FinderFrame.Rest);
            StopFinder();
            Surface.SetVisible(false);
            _resetFollowOnResume = true;
            _hasLastSnapshot = false;
            RecordUpdateTime(frameStart);
            TryTransitionToIdle(now, inputChanged: false, canSleep: true);
            return;
        }

        var inputChanged =
            !_hasLastSnapshot ||
            !SnapshotsEqual(snapshot, _lastSnapshot);

        var target = new Vector2((float)snapshot.ScreenX, (float)snapshot.ScreenY);
        var (dpiScaleX, dpiScaleY) = ResolveMonitorDpiScale((int)target.X, (int)target.Y);
        var switching = AltTabHeld();
        var foreground = NativeMethods.GetForegroundWindow();
        var focusChanged = switching != _altTabHeld || foreground != _foreground;
        if (focusChanged || _lastProtectedShellCheckTicks == 0 ||
            now - _lastProtectedShellCheckTicks >= Stopwatch.Frequency / 60)
        {
            _altTabHeld = switching;
            _foreground = foreground;
            var protectedShell =
                ProtectedShellDetector.Detect(
                    (int)Math.Round(snapshot.ScreenX),
                    (int)Math.Round(snapshot.ScreenY),
                    _windowHandle);
            var kind = ProtectedShellDetector.ClassifyForeground(foreground);
            var overMenu = kind == ProtectedShellDetector.ForegroundKind.StartOrSearch &&
                NativeMethods.GetWindowRect(foreground, out var bounds) &&
                target.X >= bounds.Left && target.X < bounds.Right && target.Y >= bounds.Top && target.Y < bounds.Bottom;
            // A DPI-unaware or system-aware client may report a different DPI
            // than the physical monitor on which we are drawing the cursor.
            protectedShell = protectedShell.ForDisplay(kind, switching, _settings.ShellCursorFallback, overMenu)
                with { Dpi = (uint)Math.Round(dpiScaleX * 96) };
            var match = kind == ProtectedShellDetector.ForegroundKind.Match;
            if (focusChanged || _lastFullscreenCheckTicks == 0 ||
                now - _lastFullscreenCheckTicks >= Stopwatch.Frequency / 10)
            {
                _fullscreenDetected = match ||
                    (kind is not (ProtectedShellDetector.ForegroundKind.SystemOverlay or ProtectedShellDetector.ForegroundKind.TaskView or
                        ProtectedShellDetector.ForegroundKind.StartOrSearch) &&
                    (_settings.EffectivePauseInFullscreen || _settings.FinderEnabled) &&
                    FullscreenDetector.IsFullscreen(foreground, _windowHandle,
                        _ownSettingsWindowHandleProvider?.Invoke() ?? nint.Zero));
                _lastFullscreenCheckTicks = now;
            }
            if (focusChanged || _lastExclusionCheck == 0 ||
                now - _lastExclusionCheck >= Stopwatch.Frequency / 10)
            {
                _excluded = FullscreenDetector.IsExcluded(_exclusions, foreground, _windowHandle,
                    (int)snapshot.ScreenX, (int)snapshot.ScreenY);
                _lastExclusionCheck = now;
            }
            var (magnifier, remote) = ProtectedShellDetector.DetectSpecialEnvironment(
                foreground, (int)Math.Round(snapshot.ScreenX), (int)Math.Round(snapshot.ScreenY));
            if (remote)
                _excluded = true;
            if (_excluded)
                protectedShell = protectedShell with { UseOriginalCursor = true, StaticOnly = true };
            else if (magnifier)
                protectedShell = protectedShell with
                {
                    IsProtected = true,
                    IsElevated = true,
                    StaticOnly = !_settings.ShellCursorFallback,
                    UseOriginalCursor = !_settings.HideNativeCursor
                };
            var shouldYield = _excluded || match || (magnifier && !_settings.HideNativeCursor) ||
                (_settings.EffectivePauseInFullscreen && _fullscreenDetected);
            // Publish the window and fullscreen decisions together. On a
            // lobby/match transition never install an intermediate frame.
            // Retry the helper on focus even if the new Shell surface looks identical.
            if ((focusChanged && protectedShell.IsProtected) ||
                protectedShell != _hit || shouldYield != _fullscreenYieldActive)
            {
                _hit = protectedShell;
                _fullscreenYieldActive = shouldYield;
                PointerEnvironmentChanged?.Invoke(_hit, shouldYield);
                inputChanged = true;
            }

            _lastProtectedShellCheckTicks = now;
        }

        var drawOverlay = snapshot.IsVisible && CursorVisibilityPolicy.ShouldRenderOverlay(
            snapshot.State, _settings.ShellCursorFallback, _hit.IsProtected || HoldNativeShell,
            _hit.IsElevated, _fullscreenYieldActive, _hit.StaticOnly);
        // Also runs on the existing idle environment probe. A scheme reload
        // doesn't necessarily change position, visibility or cursor handle.
        if (_settings.HideNativeCursor && !_fullscreenYieldActive && !_hit.StaticOnly &&
            snapshot.IsVisible && snapshot.State != CursorState.Unknown &&
            (_lastCursorCheckTicks == 0 || focusChanged || !_hasLastSnapshot ||
             _lastSnapshot.Handle != snapshot.Handle || now - _lastCursorCheckTicks >= Stopwatch.Frequency / 8))
        {
            _lastCursorCheckTicks = now;
            VerifyNativeCursor?.Invoke(snapshot, drawOverlay);
            if (_isPaused || _isClosing) return;
        }

        if (_isIdle && !inputChanged && !Surface.IsAnimating && !_feedback.Animating)
        {
            return;
        }

        var useShell = !_fullscreenYieldActive && (_hit.CanSendFrames || HoldNativeShell);
        var shellMotion = !drawOverlay && useShell && CanAnimateShell?.Invoke(snapshot) == true;

        // Keep one trajectory in monitor DIPs. Crossing a popup boundary must
        // not discard the reversals that happened just before entering it.
        bool down = snapshot.IsLeftButtonDown || snapshot.IsRightButtonDown || snapshot.IsMiddleButtonDown ||
            (_settings.FinderEnabled && (NativeMethods.GetAsyncKeyState(NativeMethods.VkXButton1) < 0 ||
                NativeMethods.GetAsyncKeyState(NativeMethods.VkXButton2) < 0));
        var wasFinding = _finder.Frame.Active;
        var wasRetracting = _finder.Frame.Retracting;
        var pressed = _interruptPending || down;
        _interruptPending = false;
        var finding = _finder.Step(target, elapsed, dpiScaleX, _settings,
            blocked: _fullscreenDetected || !snapshot.IsVisible ||
                (!drawOverlay && !shellMotion), pressed: pressed);
        // Keep the ordinary input event stream untouched. Neither feedback
        // channel is needed while yielding or showing a static/custom image.
        _feedbackAllowed = (drawOverlay || shellMotion) && !_fullscreenYieldActive && !finding.Active;
        // Statistics do not depend on animation or the cursor being visible
        // (e.g. an editor can hide the arrow while the user types).
        _statisticsAllowed = !_fullscreenYieldActive && !_hit.StaticOnly && !_hit.IsElevated;
        UpdateInputRegistration();
        if (_interrupt.CountingMouse && _statistics != null &&
            (!_hasLastSnapshot || snapshot.ScreenX != _lastSnapshot.ScreenX ||
             snapshot.ScreenY != _lastSnapshot.ScreenY || !_statistics.HasPointerSample))
            _statistics.SamplePointer(snapshot.ScreenX, snapshot.ScreenY, DateOnly.FromDateTime(DateTime.Now));
        // The idle probe only needs pointer state. Keep transient key labels
        // out of the stored snapshot and any subsequent position comparisons.
        _lastSnapshot = snapshot;
        _hasLastSnapshot = true;
        if (_feedback.Active)
        {
            var canKeyboard = _settings.KeyPulseEnabled && !_fullscreenYieldActive && !finding.Active && !_hit.StaticOnly;
            if (canKeyboard && _feedbackAllowed && _settings.KeyHoldMode == KeyboardHoldMode.Repeat)
            {
                _feedback.StepRepeats(deltaSeconds, _settings.KeyRepeatRate,
                    vk => NativeMethods.GetAsyncKeyState(vk) < 0,
                    code =>
                    {
                        var emitKey = KeycapFrame.IsPrintable(code) && !KeycapPrivacy.CanShowLetters(NativeMethods.GetForegroundWindow())
                            ? KeycapFrame.Mask : code;
                        TapKey(emitKey, 0);
                    });
            }
            // A menu can briefly have no foreground HWND, no visible cursor,
            // or a static slot. Keep aging effects that were already emitted.
            // Pausing and switching to a secure desktop still reset them.
            _feedback.Step(deltaSeconds, _feedbackAllowed && _settings.WheelPullEnabled, canKeyboard);
            var cap = _feedback.Keycap;
            if (cap.Visible && !_keyboardLayerUnavailable)
            {
                try
                {
                    var viewport = shellMotion
                        ? ShellCursorAnimator.KeyViewport(snapshot, _settings, _hit.Dpi) : default;
                    _keyboardLayers.Present(cap, viewport, _windowHandle, _settings, Surface.BurstColor);
                }
                catch (Exception error) when (error is System.ComponentModel.Win32Exception or
                    System.Runtime.InteropServices.COMException or InvalidOperationException)
                {
                    Debug.WriteLine($"Keyboard layer unavailable: {error.Message}");
                    _keyboardLayers.Dispose();
                    _keyboardLayerUnavailable = true;
                }
            }
            else _keyboardLayers.Clear();
            if (!shellMotion) cap = default;
            snapshot = snapshot with { WheelPull = _feedback.WheelPull, Keycap = cap };
        }
        if (wasFinding && !finding.Active)
        {
            _motion.Reset(target);
            if (wasRetracting || pressed) Surface.CancelFinder();
        }

        if (!drawOverlay)
        {
            Surface.SetVisible(false);
            _resetFollowOnResume = true;
            _previousLeftDown = snapshot.IsLeftButtonDown;
            _previousRightDown = snapshot.IsRightButtonDown;
            _previousMiddleDown = snapshot.IsMiddleButtonDown;
            var animating = useShell &&
                UpdateShellFrame?.Invoke(snapshot, now, deltaSeconds, finding) == true;
            RecordUpdateTime(frameStart);
            TryTransitionToIdle(now, inputChanged && shellMotion, !animating && !finding.Active && !_feedback.Animating);
            return;
        }

        if (now - _lastTopmostTicks >= Stopwatch.Frequency / 20)
        {
            EnsureTopmost();
            _lastTopmostTicks = now;
        }

        if (_resetFollowOnResume)
        {
            _motion.Reset(target);
            _resetFollowOnResume = false;
        }

        var leftRising = snapshot.IsLeftButtonDown && !_previousLeftDown;
        var rightRising = snapshot.IsRightButtonDown && !_previousRightDown;
        var middleRising = snapshot.IsMiddleButtonDown && !_previousMiddleDown;
        if ((leftRising || rightRising || middleRising) && _settings.ClickAnchorSnap)
        {
            _motion.SnapToward(target);
        }

        if (leftRising && snapshot.State == CursorState.Forbidden)
        {
            Surface.TriggerForbiddenFeedback();
        }

        _previousLeftDown = snapshot.IsLeftButtonDown;
        _previousRightDown = snapshot.IsRightButtonDown;
        _previousMiddleDown = snapshot.IsMiddleButtonDown;

        var smoothed = _motion.Step(
            target,
            deltaSeconds,
            (float)_settings.FollowFrequency,
            (float)_settings.DampingRatio);
        // Keep the visible tip on the Windows hotspot throughout the gesture.
        // Allow room for large user themes only while the finder is active.
        // Keep room for both ends of a large-to-small shape transition.
        var size = Math.Max(_settings.SizeFor(snapshot.State), Surface.VisibleSize);
        var anchor = finding.Active
            ? Math.Max(_settings.FinderStars ? 160 : CursorAnchor, 32 * Math.Ceiling(size * _settings.FinderZoom * 1.70))
            : NormalAnchor(_settings, size);
        MoveOverlay(finding.Active ? target : smoothed, anchor, dpiScaleX, dpiScaleY);
        Surface.SetFinder(finding);
        Surface.SetFeedback(snapshot.WheelPull, snapshot.Keycap);
        Surface.UpdateCursor(
            new Point(anchor, anchor),
            snapshot.State,
            snapshot.IsLeftButtonDown,
            snapshot.IsRightButtonDown,
            snapshot.IsMiddleButtonDown,
            deltaSeconds,
            _motion.Velocity,
            _smoothedFrameMilliseconds <= 0
                ? 0
                : 1_000 / _smoothedFrameMilliseconds,
            _lastUpdateMilliseconds);

        RecordUpdateTime(frameStart);

        var canSleep =
            !inputChanged &&
            !finding.Active &&
            _motion.IsSettled(target) &&
            !Surface.IsAnimating && !_feedback.Animating;
        TryTransitionToIdle(now, inputChanged, canSleep);
    }

    private void ApplyCaptureAffinity() =>
        NativeMethods.TrySetExcludeFromCapture(_windowHandle, _settings.ExcludeFromCapture);

    private void TryTransitionToIdle(long now, bool inputChanged, bool canSleep)
    {
        if (inputChanged || !canSleep)
        {
            _settledSinceTicks = 0;
            if (_isIdle)
            {
                WakeFromIdle();
            }

            return;
        }

        if (_isIdle)
        {
            return;
        }

        if (_settledSinceTicks == 0)
        {
            _settledSinceTicks = now;
            return;
        }

        if (now - _settledSinceTicks >= Stopwatch.Frequency / 8)
        {
            StopFinder(keepFeedback: true);
            lock (_framePacer)
            {
                if (_isPaused || _isClosing) return;
                _isIdle = true;
                SetHighResolutionTimer(false);
                _renderTimer?.Change(IdleTimerPeriodMs, IdleTimerPeriodMs);
            }
        }
    }

    // Normal poses only need a fraction of the transparent window. Reserve
    // extra room for high stretch, large themes, and the diagnostics panel.
    internal static double NormalAnchor(CursorSettings settings, double? size = null)
    {
        var scale = size ?? settings.SizeFor(CursorState.Arrow);
        var radius = settings.VelocityStretchStrength > 1.5 ? 72 : 52;
        // At 3x, a stretched Windows arrow with glow and a downward wheel
        // impulse can reach past the old 128 DIP half-window.
        var limit = scale > 2.4 ? 160 : CursorAnchor;
        return Math.Clamp(8 * Math.Ceiling(radius * scale / 8), settings.ShowDiagnostics ? CursorAnchor : 48, limit);
    }

    private void MoveOverlay(Vector2 screenPosition, double anchor, double dpiScaleX, double dpiScaleY)
    {
        if (_windowHandle == nint.Zero)
        {
            return;
        }

        var widthPx = Math.Max(1, (int)Math.Round(2 * anchor * dpiScaleX));
        var heightPx = Math.Max(1, (int)Math.Round(2 * anchor * dpiScaleY));
        var x = (int)Math.Round(screenPosition.X - anchor * dpiScaleX);
        var y = (int)Math.Round(screenPosition.Y - anchor * dpiScaleY);

        var sizeChanged = widthPx != _lastOverlayWidth || heightPx != _lastOverlayHeight;
        var posChanged = x != _lastOverlayX || y != _lastOverlayY;
        if (!sizeChanged && !posChanged)
        {
            return;
        }

        var flags = NativeMethods.SwpNoActivate
                    | NativeMethods.SwpNoOwnerZOrder;
        if (!sizeChanged)
        {
            flags |= NativeMethods.SwpNoSize | NativeMethods.SwpNoSendChanging;
        }

        NativeMethods.SetWindowPos(
            _windowHandle,
            NativeMethods.HwndTopmost,
            x,
            y,
            widthPx,
            heightPx,
            flags);
        _lastOverlayX = x;
        _lastOverlayY = y;
        _lastOverlayWidth = widthPx;
        _lastOverlayHeight = heightPx;
    }

    private (double ScaleX, double ScaleY) ResolveMonitorDpiScale(int screenX, int screenY)
    {
        var monitor = NativeMethods.MonitorFromPoint(
            new NativeMethods.Point { X = screenX, Y = screenY },
            NativeMethods.MonitorDefaultToNearest);
        if (monitor == _dpiMonitor && _clock.ElapsedTicks < _dpiExpires)
            return _monitorScale;
        if (NativeMethods.TryGetMonitorDpi(monitor, out var dpiX, out var dpiY))
        {
            _dpiMonitor = monitor;
            _dpiExpires = _clock.ElapsedTicks + Stopwatch.Frequency / 4;
            return _monitorScale = (dpiX / 96d, dpiY / 96d);
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        return (dpi.DpiScaleX, dpi.DpiScaleY);
    }

    private void TapKey(byte key, int holdId)
    {
        var isCap = _settings.KeyEffect == KeyboardEffect.Keycap;
        var source = CaptureKeyOrigin(isCap);
        KeycapBounds bounds = default;
        var monitor = NativeMethods.MonitorFromPoint(new NativeMethods.Point
        {
            X = (int)Math.Round(source.Center.X), Y = (int)Math.Round(source.Center.Y)
        }, NativeMethods.MonitorDefaultToNearest);
        var info = new NativeMethods.MonitorInfo
            { Size = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MonitorInfo>() };
        if (NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            var r = info.MonitorBounds;
            bounds = new(r.Left, r.Top, r.Right, r.Bottom);
        }
        _feedback.Tap(key, _settings.EffectiveKeyEffect, source, bounds,
            isCap ? _settings.KeycapSize : _settings.KeyGlyphSize, holdId);
    }

    private static bool SnapshotsEqual(
        CursorSnapshot left,
        CursorSnapshot right) =>
        Math.Abs(left.ScreenX - right.ScreenX) < 0.01 &&
        Math.Abs(left.ScreenY - right.ScreenY) < 0.01 &&
        left.Handle == right.Handle &&
        left.IsVisible == right.IsVisible &&
        left.IsLeftButtonDown == right.IsLeftButtonDown &&
        left.IsRightButtonDown == right.IsRightButtonDown &&
        left.IsMiddleButtonDown == right.IsMiddleButtonDown;

    private KeyOrigin CaptureKeyOrigin(bool isCap)
    {
        // Sample the visible spring pose at the event, not the next render.
        // Multiple key-downs can share a frame without moving older sprites.
        if (!_resetFollowOnResume && _lastOverlayX != int.MinValue)
        {
            var center = isCap ? Surface.KeycapAnchor : Surface.BurstCenter;
            var actual = VisualTreeHelper.GetDpi(Surface);
            var (dx, dy) = (actual.DpiScaleX, actual.DpiScaleY);
            return new(new Vector2((float)(_lastOverlayX + center.X * dx),
                (float)(_lastOverlayY + center.Y * dy)), (float)dx);
        }
        var state = _lastSnapshot.State;
        var (x, y) = KeyboardLayout.Center(_settings, state);
        var size = _settings.SizeFor(state);
        var dpi = _hit.Dpi == 0 ? 96u : _hit.Dpi;
        var scale = SystemCursorScale.ResolveCanvasSize(size, dpi) / (32 * size);
        var tip = !_settings.CompatibilityMode && NativeMethods.GetPhysicalCursorPos(out var pos) ? new Vector2(pos.X, pos.Y) :
            new Vector2((float)_lastSnapshot.ScreenX, (float)_lastSnapshot.ScreenY);
        var effectScale = Math.Min(scale,
            ShellCursorAnimator.FrameSize(_settings, dpi, state) / KeyboardLayout.ShellSide(_settings));
        return new(isCap ? tip : tip + new Vector2((float)(x * size * scale), (float)(y * size * scale)),
            (float)effectScale, Native: true);
    }

    private nint WindowMessageHook(
        nint window,
        int message,
        nint wParam,
        nint lParam,
        ref bool handled)
    {
        if (message == FinderInterrupt.WmInput && !_isPaused && !_isClosing &&
            _interrupt.Read(lParam, out var pressed, out var wheelDelta, out var key, out var holdId, out var virtualKey,
                (_feedbackAllowed || _feedback.HasHeld) && _settings.KeyPulseEnabled,
                _settings.ShowKeyLetters,
                symbolsOnly: !_settings.ShowKeyLetters))
        {
            if (!pressed && holdId != 0)
            {
                if (_feedback.IsHeld(holdId))
                {
                    _feedback.Release(holdId);
                    if (_isIdle) WakeFromIdle();
                }
            }
            else if (pressed && _finder.Frame.Active && !_finder.Frame.Retracting && !_interruptPending)
            {
                // Interrupt a shake even if the key is released by the next frame.
                _interruptPending = true;
                Dispatcher.InvokeAsync(() =>
                {
                    if (_interruptPending && !_isPaused && !_isClosing) RenderFrame();
                }, System.Windows.Threading.DispatcherPriority.Render);
            }
            else if (_feedbackAllowed)
            {
                if (wheelDelta != 0 && _settings.WheelPullEnabled) _feedback.Roll(wheelDelta);
                if (key != 0 && _settings.KeyPulseEnabled && !_feedback.IsHeld(holdId))
                {
                    if (KeycapFrame.IsPrintable(key) && !KeycapPrivacy.CanShowLetters(NativeMethods.GetForegroundWindow()))
                        key = KeycapFrame.Mask;
                    if (_settings.KeyHoldMode == KeyboardHoldMode.Repeat && holdId != 0)
                    {
                        TapKey(key, 0);
                        _feedback.BeginRepeat(holdId, key, virtualKey);
                    }
                    else
                    {
                        TapKey(key, holdId);
                    }
                }
                if (_feedback.Animating && _isIdle) WakeFromIdle();
            }
        }

        if (message is 0x001a or 0x007e or 0x031a) // WM_SETTINGCHANGE, WM_DISPLAYCHANGE, WM_THEMECHANGED
        {
            if (message == 0x007e) _statistics?.ForgetPointer();
            // Only mark the next render. Never replace cursors inside a
            // broadcast, which can arrive during a change of our own.
            _lastCursorCheckTicks = 0;
            _dpiExpires = 0;
            _lastProtectedShellCheckTicks = -Stopwatch.Frequency;
        }
        if (message == NativeMethods.WmHotKey &&
            wParam.ToInt32() == EmergencyHotkeyId)
        {
            handled = true;
            EmergencyToggleRequested?.Invoke(this, EventArgs.Empty);
        }

        return nint.Zero;
    }

    private void EnsureTopmost()
    {
        if (_windowHandle == nint.Zero || !IsVisible)
        {
            return;
        }

        NativeMethods.SetWindowPos(
            _windowHandle,
            NativeMethods.HwndTopmost,
            0,
            0,
            0,
            0,
            NativeMethods.SwpNoMove
            | NativeMethods.SwpNoSize
            | NativeMethods.SwpNoActivate
            | NativeMethods.SwpNoOwnerZOrder
            | NativeMethods.SwpNoSendChanging);
    }

    private void RecordUpdateTime(long frameStart)
    {
        var updateTicks = Stopwatch.GetTimestamp() - frameStart;
        _lastUpdateMilliseconds =
            updateTicks * 1_000d / Stopwatch.Frequency;
        _totalUpdateTicks += updateTicks;
        _renderedFrames++;
    }
}

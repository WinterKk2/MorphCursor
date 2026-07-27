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
    private CursorSettings _settings;
    private readonly CursorTracker _tracker = new();
    private readonly SpringMotion _motion = new();
    private readonly FramePacer _framePacer = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private System.Threading.Timer? _renderTimer;
    private long _renderLoopStartTicks;
    private long _lastRenderTicks;
    private long _lastTopmostTicks;
    private long _lastProtectedShellCheckTicks;
    private long _renderedFrames;
    private long _totalUpdateTicks;
    private double _smoothedFrameMilliseconds;
    private double _lastUpdateMilliseconds;
    private nint _windowHandle;
    private HwndSource? _windowSource;
    private bool _pointerOverProtectedShell;
    private uint _protectedShellDpi = 96;
    private bool _highResolutionTimerActive;
    private int _renderCallbackPending;
    private bool _isClosing;

    public event EventHandler? EmergencyToggleRequested;

    public event Action<bool, uint>? ProtectedShellChanged;

    public bool IsEmergencyHotkeyRegistered { get; private set; }

    public OverlayWindow(CursorSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = OverlaySize;
        Height = OverlaySize;

        Surface.Configure(settings);
        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    public void ApplySettings(CursorSettings settings)
    {
        _settings = settings.Normalize();
        Surface.ApplySettings(_settings);
    }

    public void SetDiagnostics(bool visible)
    {
        _settings = _settings with { ShowDiagnostics = visible };
        Surface.SetDiagnostics(visible);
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
            "WPF compact layered renderer / high-resolution cursor loop",
            _renderedFrames,
            elapsedSeconds,
            _renderedFrames / elapsedSeconds,
            averageUpdateMilliseconds,
            _settings.RefreshRate);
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
        _renderLoopStartTicks = _clock.ElapsedTicks;
        _highResolutionTimerActive =
            NativeMethods.timeBeginPeriod(1) == 0;
        _renderTimer = new System.Threading.Timer(
            QueueRenderFrame,
            null,
            dueTime: 0,
            period: 2);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _isClosing = true;
        _renderTimer?.Dispose();
        _renderTimer = null;
        if (_highResolutionTimerActive)
        {
            NativeMethods.timeEndPeriod(1);
            _highResolutionTimerActive = false;
        }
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

    private void QueueRenderFrame(object? state)
    {
        var now = _clock.ElapsedTicks;
        var schedulingRefreshRate = Math.Min(
            240,
            _settings.RefreshRate + 2);
        lock (_framePacer)
        {
            if (!_framePacer.ShouldRender(
                    now,
                    Stopwatch.Frequency,
                    schedulingRefreshRate))
            {
                return;
            }
        }

        if (_isClosing ||
            Interlocked.CompareExchange(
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
                new Action(() =>
                {
                    try
                    {
                        RenderFrame();
                    }
                    finally
                    {
                        Interlocked.Exchange(
                            ref _renderCallbackPending,
                            0);
                    }
                }));
        }
        catch (InvalidOperationException)
        {
            Interlocked.Exchange(ref _renderCallbackPending, 0);
        }
    }

    private void RenderFrame()
    {
        if (_isClosing)
        {
            return;
        }

        var now = _clock.ElapsedTicks;
        if (now - _lastTopmostTicks >= Stopwatch.Frequency / 20)
        {
            EnsureTopmost();
            _lastTopmostTicks = now;
        }

        var deltaSeconds = _lastRenderTicks == 0
            ? 1f / _settings.RefreshRate
            : (float)(now - _lastRenderTicks) / Stopwatch.Frequency;
        _lastRenderTicks = now;
        var frameMilliseconds = deltaSeconds * 1_000d;
        _smoothedFrameMilliseconds = _smoothedFrameMilliseconds == 0
            ? frameMilliseconds
            : _smoothedFrameMilliseconds * 0.9 + frameMilliseconds * 0.1;
        var frameStart = Stopwatch.GetTimestamp();

        if (!_tracker.TryGetSnapshot(out var snapshot) || !snapshot.IsVisible)
        {
            Surface.SetVisible(false);
            RecordUpdateTime(frameStart);
            return;
        }

        if (now - _lastProtectedShellCheckTicks >= Stopwatch.Frequency / 60)
        {
            var protectedShell =
                ProtectedShellDetector.Detect(
                    (int)Math.Round(snapshot.ScreenX),
                    (int)Math.Round(snapshot.ScreenY),
                    _windowHandle);
            if (protectedShell.IsProtected != _pointerOverProtectedShell ||
                protectedShell.Dpi != _protectedShellDpi)
            {
                _pointerOverProtectedShell = protectedShell.IsProtected;
                _protectedShellDpi = protectedShell.Dpi;
                ProtectedShellChanged?.Invoke(
                    protectedShell.IsProtected,
                    protectedShell.Dpi);
            }

            _lastProtectedShellCheckTicks = now;
        }

        // Unknown handles are application-defined cursors such as zoom,
        // brush, pen, crop, and canvas tools. Their native cursor remains
        // visible, so the overlay must yield instead of drawing a second
        // generic arrow over it.
        if (!CursorVisibilityPolicy.ShouldRenderOverlay(
                snapshot.State,
                _settings.ShellCursorFallback,
                _pointerOverProtectedShell))
        {
            Surface.SetVisible(false);
            RecordUpdateTime(frameStart);
            return;
        }

        var smoothed = _motion.Step(
            new Vector2(
                (float)snapshot.ScreenX,
                (float)snapshot.ScreenY),
            deltaSeconds,
            (float)_settings.FollowFrequency,
            (float)_settings.DampingRatio);
        MoveOverlay(smoothed);

        Surface.UpdateCursor(
            new Point(CursorAnchor, CursorAnchor),
            snapshot.State,
            snapshot.IsLeftButtonDown,
            snapshot.IsRightButtonDown,
            deltaSeconds,
            _motion.Velocity,
            _smoothedFrameMilliseconds <= 0
                ? 0
                : 1_000 / _smoothedFrameMilliseconds,
            _lastUpdateMilliseconds);
        RecordUpdateTime(frameStart);
    }

    private void MoveOverlay(Vector2 screenPosition)
    {
        if (_windowHandle == nint.Zero)
        {
            return;
        }

        var dpi = VisualTreeHelper.GetDpi(this);
        var x = (int)Math.Round(
            screenPosition.X - CursorAnchor * dpi.DpiScaleX);
        var y = (int)Math.Round(
            screenPosition.Y - CursorAnchor * dpi.DpiScaleY);
        NativeMethods.SetWindowPos(
            _windowHandle,
            NativeMethods.HwndTopmost,
            x,
            y,
            0,
            0,
            NativeMethods.SwpNoSize
            | NativeMethods.SwpNoActivate
            | NativeMethods.SwpNoOwnerZOrder
            | NativeMethods.SwpNoSendChanging);
    }

    private nint WindowMessageHook(
        nint window,
        int message,
        nint wParam,
        nint lParam,
        ref bool handled)
    {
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

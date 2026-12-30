using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using MorphCursor.App.Rendering;
using MorphCursor.Core;
using Point = System.Windows.Point;

namespace MorphCursor.App;

// Send a repeatable gesture through the same detector and renderer as the desktop.
// The demonstration never moves a real cursor or generates input events.
public sealed class FinderSample : FrameworkElement
{
    private readonly CursorSurface _surface = new();
    private readonly PointerFinder _finder = new();
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private CursorSettings _settings = new();
    private Vector2 _previous;
    private int _sample;
    private bool _pressed;
    internal bool Fast { get; set; } = true;
    internal event Action<double>? ZoomChanged;
    private double _shownZoom = 1;

    private void ShowZoom(double scale)
    {
        var rounded = Math.Round(scale, 1);
        if (rounded == _shownZoom) return;
        _shownZoom = rounded;
        ZoomChanged?.Invoke(rounded);
    }

    internal void Interrupt()
    {
        if (_finder.Frame.Active) _pressed = true;
        else if (_timer.IsEnabled || _sample != 0) Stop();
    }

    public FinderSample()
    {
        _timer.Tick += (_, _) => AdvanceTo(_clock.Elapsed.TotalSeconds);
        Unloaded += (_, _) => Stop();
    }

    public void Configure(CursorSettings settings)
    {
        _settings = settings with { CursorSize = .75, ShapeSizes = CursorSizes.Empty, ShowDiagnostics = false };
        _surface.Configure(_settings);
        Stop();
    }

    public void Play()
    {
        Stop();
        if (!_settings.FinderEnabled) return;
        _clock.Restart();
        _timer.Start();
    }

    public void Stop()
    {
        _timer.Stop();
        _clock.Reset();
        _sample = 0;
        _pressed = false;
        _previous = Vector2.Zero;
        ShowZoom(1);
        _finder.Reset();
        _surface.SetVisible(false);
        _surface.SetFinder(FinderFrame.Rest);
        _surface.UpdateCursor(new Point(-26, -22), CursorState.Arrow, false, false, 0, Vector2.Zero, 60, 0);
        InvalidateVisual();
    }

    internal void AdvanceTo(double seconds)
    {
        const double dt = 1d / 120;
        var untilMoved = _settings.FinderHoldSeconds < 0;
        var duration = untilMoved
            ? 4.4
            : Math.Min(8.5, 2.0 + Math.Clamp(_settings.FinderHoldSeconds, 0.3, 10) + 0.8);
        var target = (int)(Math.Min(duration, seconds) / dt);
        while (_sample < target)
        {
            if (_sample == 0) _finder.Step(Vector2.Zero, dt, 1, _settings);
            var t = ++_sample * dt;
            // Finish with a decisive brake, leaving room to see the hold and overshoot.
            var amplitude = Fast ? 75 + 102 * Math.Clamp((t - .52) / .81, 0, 1) : 72;
            var phase = t * (Fast ? 10 : 9) * Math.PI;
            double x = 0;
            if (t < 2) x = Math.Sin(phase) * amplitude;
            else if (untilMoved && t >= 3.4) x = Math.Min(1, (t - 3.4) / 0.25) * 32;
            var point = _pressed ? _previous : new Vector2((float)x, (float)(x * .15));
            var frame = _finder.Step(point, dt, 1, _settings, pressed: _pressed);
            var origin = new Point(point.X * .23 - 26, point.Y * .36 - 22);
            _surface.SetFinder(frame);
            _surface.UpdateCursor(origin, CursorState.Arrow,
                false, false, dt, (point - _previous) * 120, 60, 0);
            _previous = point;
        }
        ShowZoom(_finder.Frame.Scale);
        InvalidateVisual();
        if (seconds >= duration || (_pressed && !_finder.Frame.Active))
        {
            _clock.Stop();
            _timer.Stop();
        }
    }

    protected override void OnRender(DrawingContext context)
    {
        base.OnRender(context);
        context.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
        _surface.RenderContent(context);
        context.Pop();
    }
}

using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using MorphCursor.App.Rendering;
using MorphCursor.Core;
using Point = System.Windows.Point;

namespace MorphCursor.App;

// Paint the same geometry as the overlay, without installing or hiding system cursors.
public sealed class PointerSample : FrameworkElement
{
    private readonly CursorSurface _surface = new();
    private readonly Stopwatch _pressTime = new();
    private readonly DispatcherTimer _timer;
    private CursorSettings? _settings;
    private double _previousTime;
    private int _button;
    private int _heldButtons;
    private double _releaseAt;
    public bool IsHolding => _heldButtons != 0;
    private bool _large;

    public PointerSample()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += Animate;
        Unloaded += (_, _) => _timer.Stop();
    }

    public void Configure(CursorSettings settings, bool large = false)
    {
        if (_settings == settings && _large == large)
            return;

        if (_settings?.Preset != settings.Preset)
        {
            _timer.Stop();
            _heldButtons = 0;
            _surface.SetVisible(false);
        }
        _large = large;
        _settings = settings;
        _surface.SetVisible(true);
        _surface.Configure(settings with { CursorSize = 1, ShowDiagnostics = false });
        InvalidateVisual();
    }

    // A disabled button must not hide a color or spring preview when
    // another button still has a suitable animation assigned.
    public void ReplayLastPress() => PreviewAssigned(preferColor: false);

    public void PreviewColor() => PreviewAssigned(preferColor: true);

    private void PreviewAssigned(bool preferColor)
    {
        if (_settings is null)
            return;

        ButtonAnimation[] animations =
        [
            _settings.LeftButtonAnimation,
            _settings.MiddleButtonAnimation,
            _settings.RightButtonAnimation
        ];
        int button = preferColor ? Array.IndexOf(animations, ButtonAnimation.Secondary) : _button;
        if (button < 0)
            button = Array.IndexOf(animations, ButtonAnimation.Squeeze);
        if (button < 0 || animations[button] == ButtonAnimation.None)
            button = Array.FindIndex(animations, animation => animation != ButtonAnimation.None);
        if (button >= 0)
            Press(button);
    }

    public void Press(int button, bool hold = false)
    {
        _button = button;
        _heldButtons = hold ? _heldButtons | (1 << button) : 0;
        _releaseAt = hold ? 0 : 0.28;
        _pressTime.Restart();
        _previousTime = 0;
        _timer.Start();
        Animate(null, EventArgs.Empty);
    }

    public void Release(int? button = null)
    {
        if (!IsHolding)
            return;

        _heldButtons = button is int index ? _heldButtons & ~(1 << index) : 0;
        _previousTime = _pressTime.Elapsed.TotalSeconds;
        _timer.Start();
        Animate(null, EventArgs.Empty);
    }

    private void Animate(object? sender, EventArgs e)
    {
        double time = _pressTime.Elapsed.TotalSeconds;
        Advance(_button, time < _releaseAt, Math.Clamp(time - _previousTime, 1d / 120, .04));
        _previousTime = time;
        if (time >= _releaseAt && !_surface.IsAnimating)
            _timer.Stop();
    }

    internal void Advance(int button, bool down, double seconds)
    {
        // The preview controls use left / middle / right in display order.
        int buttons = IsHolding ? _heldButtons : down ? 1 << button : 0;
        _surface.UpdateCursor(new Point(), CursorState.Arrow, (buttons & 1) != 0,
            (buttons & 4) != 0, (buttons & 2) != 0, seconds, Vector2.Zero, 60, 0);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_settings is null || ActualHeight < 1 || ActualWidth < 1)
            return;

        // Center each silhouette around its own optical center rather than its tip.
        var (cx, cy, extent) = _settings.BaseStyle switch
        {
            CursorBaseStyle.Chevron => (7.4, 8.8, 20d),
            CursorBaseStyle.Dot => (0d, 0d, 15d),
            CursorBaseStyle.WindowsArrow => (6.8, 10.5, 26d),
            _ => (6.7, 10.4, 25d)
        };
        double fit = Math.Min(ActualWidth, ActualHeight) / extent;
        double zoom = _large ? .46 * Math.Sqrt(_settings.CursorSize / .8) : .74;
        double scale = fit * Math.Min(zoom, .77);

        dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.PushTransform(new TranslateTransform(-cx, -cy));
        _surface.RenderForBenchmark(dc);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }
}

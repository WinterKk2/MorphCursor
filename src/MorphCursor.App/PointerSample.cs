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
    private readonly InputFeedback _feedback = new();
    private CursorState _state = CursorState.Arrow;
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

    public void Configure(CursorSettings settings, bool large = false, CursorState state = CursorState.Arrow)
    {
        if (_settings == settings && _large == large && state == _state)
            return;

        if (_settings?.Preset != settings.Preset || state != _state ||
            _settings.KeyPulseEnabled != settings.KeyPulseEnabled || _settings.ShowKeyLetters != settings.ShowKeyLetters ||
            _settings.KeyEffect != settings.KeyEffect || _settings.KeyHoldMode != settings.KeyHoldMode)
        {
            _timer.Stop();
            _heldButtons = 0;
            _releaseAt = 0;
            _feedback.Reset();
            _state = state;
            _surface.ResetNativeFrame(state);
        }
        _large = large;
        _settings = settings;
        _surface.SetVisible(true);
        _surface.Configure(settings with { CursorSize = 1, ShapeSizes = CursorSizes.Empty, ShowDiagnostics = false });
        InvalidateVisual();
    }

    internal void DemoInput(int wheelDelta, byte key = (byte)'A')
    {
        if (wheelDelta == 0)
        {
            var effect = _settings?.EffectiveKeyEffect ?? KeyboardEffect.Keycap;
            if (_settings?.ShowKeyLetters != true) key = KeycapFrame.Mask;
            _feedback.Tap(key, effect);
        }
        else _feedback.Roll(wheelDelta);
        EnsureDemoTimer();
    }

    internal void DemoKeyDown(byte key, int holdId, ushort virtualKey)
    {
        var effect = _settings?.EffectiveKeyEffect ?? KeyboardEffect.Keycap;
        if (_settings?.ShowKeyLetters != true) key = KeycapFrame.Mask;
        if (holdId != 0 && _feedback.IsHeld(holdId)) return;
        if (_settings?.KeyHoldMode == KeyboardHoldMode.Repeat && holdId != 0)
        {
            _feedback.Tap(key, effect);
            _feedback.BeginRepeat(holdId, key, virtualKey);
        }
        else
        {
            _feedback.Tap(key, effect, holdId: holdId);
        }
        EnsureDemoTimer();
    }

    internal void DemoKeyUp(int holdId)
    {
        if (holdId == 0 || !_feedback.IsHeld(holdId)) return;
        _feedback.Release(holdId);
        EnsureDemoTimer();
    }

    internal void ReleaseDemoKeys()
    {
        if (!_feedback.HasHeld) return;
        _feedback.ClearKeycap();
        InvalidateVisual();
    }

    private void EnsureDemoTimer()
    {
        if (_timer.IsEnabled) return;
        _releaseAt = 0;
        _previousTime = 0;
        _pressTime.Restart();
        _timer.Start();
        Animate(null, EventArgs.Empty);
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
        if (time >= _releaseAt && !_feedback.Active &&
            (!_surface.IsAnimating || (_state is CursorState.Wait or CursorState.AppStarting && time > .8)))
            _timer.Stop();
    }

    internal void Advance(int button, bool down, double seconds)
    {
        // The preview controls use left / middle / right in display order.
        int buttons = IsHolding ? _heldButtons : down ? 1 << button : 0;
        if (_settings?.KeyHoldMode == KeyboardHoldMode.Repeat)
        {
            var effect = _settings.EffectiveKeyEffect;
            _feedback.StepRepeats(seconds, _settings.KeyRepeatRate,
                vk => Interop.NativeMethods.GetAsyncKeyState(vk) < 0,
                code => _feedback.Tap(code, effect));
        }
        _feedback.Step(seconds);
        _surface.SetFeedback(_feedback.WheelPull, _feedback.Keycap);
        _surface.UpdateCursor(new Point(), _state, (buttons & 1) != 0,
            (buttons & 4) != 0, (buttons & 2) != 0, seconds, Vector2.Zero, 60, 0);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_settings is null || ActualHeight < 1 || ActualWidth < 1)
            return;

        // Center each silhouette around its own optical center rather than its tip.
        var (cx, cy) = KeyboardLayout.Center(_settings, _state);
        var extent = _settings.BaseStyle switch
        {
            CursorBaseStyle.Chevron => 20d,
            CursorBaseStyle.Dot => 15d,
            CursorBaseStyle.WindowsArrow => 26d,
            _ => 25d
        };
        extent = _state switch
        {
            CursorState.Arrow or CursorState.Unknown or CursorState.UpArrow => extent,
            CursorState.Help or CursorState.AppStarting => 32d,
            _ => 30d
        };
        double fit = Math.Min(ActualWidth, ActualHeight) / extent;
        double zoom = _large ? .43 * Math.Sqrt(_settings.SizeFor(_state) / .8) : .74;
        double scale = fit * Math.Min(zoom, .84);

        var effectScale = Math.Min(1.12, Math.Min(ActualWidth / 265, ActualHeight / 200));
        if (_feedback.Keycap.Burst != null)
            // The preview arrow is much larger than the desktop pointer.
            // Let the glyphs clear the silhouette without inflating their type.
            _surface.DrawKeycap(dc, new Point(ActualWidth / 2, ActualHeight / 2), effectScale,
                burstDistance: Math.Min(1.45, Math.Max(1, scale / 2.6)));
        dc.PushTransform(new TranslateTransform(ActualWidth / 2, ActualHeight / 2));
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.PushTransform(new TranslateTransform(-cx, -cy));
        _surface.RenderContent(dc, keycapScale: 0);
        dc.Pop();
        dc.Pop();
        dc.Pop();
        // Keep labels readable at every pointer size without magnifying them
        // along with the cursor or clipping wide keys in the preview.
        if (_feedback.Keycap.Visible && _feedback.Keycap.Burst == null)
            _surface.DrawKeycap(dc, new Point(ActualWidth * .5, ActualHeight * .5),
                Math.Min(effectScale, Math.Min(ActualWidth, ActualHeight) / (184 * _settings.KeycapSize)));
    }
}

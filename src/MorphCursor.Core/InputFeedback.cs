namespace MorphCursor.Core;

// The wheel drives a spring. The keycap has its own lifetime and never
// changes the shape, click target or wheel response of the pointer.
public sealed class InputFeedback
{
    private Pulse _wheel;
    private KeyBurst? _burst;
    private KeycapSet? _caps;
    private int _revision;
    public double WheelPull => _wheel.Position;
    public KeycapFrame Keycap { get; private set; }
    public bool Active => _wheel.Active || Keycap.Visible;

    public void Roll(int delta)
    {
        // Windows reports upward motion as positive. Screen Y increases down.
        _wheel.Push(-delta * (37d / 120), 62);
    }

    public void Tap(byte code = KeycapFrame.Mask, KeyboardEffect effect = KeyboardEffect.Keycap,
        KeyOrigin source = default, KeycapBounds bounds = default, double size = 1)
    {
        // Never combine repeated or masked keys. All events between two
        // renders emit their own sprite, even at low display refresh rates.
        if (effect == KeyboardEffect.Keycap)
        {
            _burst?.Clear();
            _caps ??= new KeycapSet();
            _caps.Spawn(code, source, bounds, size, ++_revision);
            Keycap = _caps.Items[^1] with { Caps = _caps, Revision = _revision };
            return;
        }
        _caps?.Clear();
        _burst ??= new KeyBurst();
        _burst.Spawn(code, effect == KeyboardEffect.Symbols || code == KeycapFrame.Mask, source);
        Keycap = new() { Burst = _burst, Revision = ++_revision };
    }

    public void ClearKeycap()
    {
        _burst?.Clear();
        _caps?.Clear();
        Keycap = default;
    }

    public void Step(double elapsed, bool wheel = true, bool keyboard = true)
    {
        if (!double.IsFinite(elapsed) || elapsed < 0 || elapsed > .5)
        {
            Reset();
            return;
        }
        if (wheel) _wheel.Step(elapsed, 19, 25);
        else _wheel = default;
        if (!Keycap.Visible) return;
        if (!keyboard)
        {
            ClearKeycap();
            return;
        }
        if (Keycap.Burst is { } burst)
        {
            burst.Step((float)elapsed);
            Keycap = burst.Items.IsEmpty ? default : Keycap with { Revision = ++_revision };
            return;
        }
        if (Keycap.Caps is { } caps)
        {
            if (caps.Step((float)elapsed)) ++_revision;
            Keycap = caps.Items.IsEmpty ? default : caps.Items[^1] with { Caps = caps, Revision = _revision };
        }
    }

    public void Reset()
    {
        _wheel = default;
        ClearKeycap();
    }

    private struct Pulse
    {
        public double Position;
        private double _speed;
        public readonly bool Active => Position != 0 || _speed != 0;

        public void Push(double impulse, double limit) =>
            _speed = Math.Clamp(_speed + impulse, -limit, limit);

        public void Step(double dt, double decay, double frequency)
        {
            if (!Active) return;
            var (s, c) = Math.SinCos(frequency * dt);
            var envelope = Math.Exp(-decay * dt);
            var b = (_speed + decay * Position) / frequency;
            var x = (Position * c + b * s) * envelope;
            _speed = (b * c - Position * s) * frequency * envelope - decay * x;
            Position = Math.Clamp(x, -1, 1);
            if (Position != x) _speed = 0;
            if (Math.Abs(Position) < .001 && Math.Abs(_speed) < .025) this = default;
        }
    }
}

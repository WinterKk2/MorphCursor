namespace MorphCursor.Core;

// The wheel drives a spring. The keycap has its own lifetime and never
// changes the shape, click target or wheel response of the pointer.
public sealed class InputFeedback
{
    public const float FullCharge = 1.2f;
    public const float MaxHoldSeconds = 60f;
    public const double RepeatInitialDelay = 0.28;
    private Pulse _wheel;
    private KeyBurst? _burst;
    private KeycapSet? _caps;
    private readonly List<RepeatKey> _repeats = [];
    private int _revision;
    public double WheelPull => _wheel.Position;
    public KeycapFrame Keycap { get; private set; }
    public bool Active => _wheel.Active || Keycap.Visible || _repeats.Count > 0;

    private struct RepeatKey
    {
        public int HoldId;
        public byte Code;
        public ushort VirtualKey;
        public double Accumulator;
        public bool Repeating;
    }

    public void Roll(int delta)
    {
        // Windows reports upward motion as positive. Screen Y increases down.
        _wheel.Push(-delta * (37d / 120), 62);
    }

    public bool IsHeld(int id)
    {
        if (id == 0) return false;
        if (_caps?.Has(id) == true || _burst?.Has(id) == true) return true;
        foreach (var item in _repeats)
            if (item.HoldId == id) return true;
        return false;
    }

    public bool HasHeld
    {
        get
        {
            if (_repeats.Count > 0) return true;
            if (_caps != null)
                foreach (var cap in _caps.Items)
                    if (cap.Held) return true;
            if (_burst != null)
                foreach (var item in _burst.Items)
                    if (item.Held) return true;
            return false;
        }
    }

    public bool Animating
    {
        get
        {
            if (_wheel.Active || _repeats.Count > 0) return true;
            if (_caps != null)
                foreach (var cap in _caps.Items)
                    if (!cap.Held || cap.PressTime < MaxHoldSeconds) return true;
            if (_burst != null)
                foreach (var item in _burst.Items)
                    if (!item.Held || item.Age < MaxHoldSeconds) return true;
            return false;
        }
    }

    public void BeginRepeat(int holdId, byte code, ushort virtualKey)
    {
        if (holdId == 0 || IsHeld(holdId) || _repeats.Count >= 16) return;
        _repeats.Add(new RepeatKey { HoldId = holdId, Code = code, VirtualKey = virtualKey });
    }

    public void StepRepeats(double elapsed, int rate, Func<ushort, bool>? isStillDown, Action<byte> emit)
    {
        if (_repeats.Count == 0 || !double.IsFinite(elapsed) || elapsed <= 0) return;
        var interval = 1d / Math.Clamp(rate, 2, 24);
        var dt = Math.Min(elapsed, .25);
        for (int i = _repeats.Count - 1; i >= 0; i--)
        {
            var item = _repeats[i];
            if (isStillDown != null && item.VirtualKey != 0 && !isStillDown(item.VirtualKey))
            {
                _repeats.RemoveAt(i);
                continue;
            }
            item.Accumulator += dt;
            if (!item.Repeating)
            {
                if (item.Accumulator < RepeatInitialDelay)
                {
                    _repeats[i] = item;
                    continue;
                }
                item.Accumulator -= RepeatInitialDelay;
                item.Repeating = true;
                emit(item.Code);
            }
            int fired = 0;
            while (item.Accumulator >= interval && fired < 3)
            {
                item.Accumulator -= interval;
                emit(item.Code);
                fired++;
            }
            if (item.Accumulator >= interval) item.Accumulator %= interval;
            _repeats[i] = item;
        }
    }

    public void Release(int id)
    {
        if (id == 0) return;
        for (int i = _repeats.Count - 1; i >= 0; i--)
            if (_repeats[i].HoldId == id)
                _repeats.RemoveAt(i);
        if (_caps?.Release(id) == true)
            Keycap = _caps.Items[^1] with { Caps = _caps, Revision = ++_revision };
        else if (_burst?.Release(id) == true)
            Keycap = new() { Burst = _burst, Revision = ++_revision };
    }

    public void Tap(byte code = KeycapFrame.Mask, KeyboardEffect effect = KeyboardEffect.Keycap,
        KeyOrigin source = default, KeycapBounds bounds = default, double size = 1, int holdId = 0)
    {
        // 0 denotes a complete tap (preview or a key without a break event).
        // Match physical keys independently of the privacy-filtered glyph.
        if (IsHeld(holdId)) return;
        if (effect == KeyboardEffect.Keycap)
        {
            _burst?.Clear();
            _caps ??= new KeycapSet();
            _caps.Spawn(code, source, bounds, size, ++_revision, holdId);
            Keycap = _caps.Items[^1] with { Caps = _caps, Revision = _revision };
            return;
        }
        _caps?.Clear();
        _burst ??= new KeyBurst();
        _burst.Spawn(code, effect == KeyboardEffect.Symbols || code == KeycapFrame.Mask, source, bounds, size, holdId);
        Keycap = new() { Burst = _burst, Revision = ++_revision };
    }

    public void ClearKeycap()
    {
        _repeats.Clear();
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
            if (burst.Step((float)elapsed)) ++_revision;
            Keycap = burst.Items.IsEmpty ? default : Keycap with { Revision = _revision };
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

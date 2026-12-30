using System.Numerics;

namespace MorphCursor.Core;

public readonly record struct FinderFrame(double Scale, JellyPose Jelly, bool Active)
{
    public bool EmitStars { get; init; }
    public bool Retracting { get; init; }
    public float StarOpacity { get; init; }
    public Vector2 Travel { get; init; }
    public static FinderFrame Rest => new(1, default, false);
}

// Positions come from Windows, before the follow spring. All motion is in DIPs.
public sealed class PointerFinder
{
    private const double Window = .56;
    private const double HoldMoveThreshold = 14;
    public const double DizzyAfterglowSeconds = .85;
    private readonly Queue<(Vector2 Point, double Time)> _path = new(128);
    private readonly JellyMotion _jelly = new();
    private Vector2 _previous, _sample, _holdOrigin;
    private double _time, _lastMotion, _dpi, _speed;
    private double _age, _stopAge, _shrinkAge, _initialScale, _holdScale, _drive, _releaseDrive;
    private bool _tracking, _running, _stopped, _shrinking, _dizzyTriggered;
    private double _speedMean, _zoomSpeed, _movingSpeed, _lastShake, _shakeSince;
    private FinderFrame _beforePress;
    private double _retractTime;

    public const double ClickDuration = .150;
    public const double FullZoomSpeed = 3000;
    public static double ZoomAtSpeed(double speed, int maxZoom) =>
        1 + (Math.Clamp(maxZoom, 2, 7) - 1) * Math.Clamp(speed / FullZoomSpeed, 0, 1);

    public FinderFrame Frame { get; private set; } = FinderFrame.Rest;

    public void Reset()
    {
        _path.Clear();
        _tracking = _running = _stopped = _shrinking = _dizzyTriggered = false;
        _jelly.Reset();
        _holdOrigin = default;
        _time = _speed = _age = _stopAge = _shrinkAge = _holdScale = _drive = _releaseDrive = 0;
        _speedMean = _zoomSpeed = _movingSpeed = _lastShake = _shakeSince = _retractTime = 0;
        _beforePress = default;
        Frame = FinderFrame.Rest;
    }

    private FinderFrame Retract(double dt)
    {
        if (!Frame.Retracting)
        {
            if (!Frame.Active)
            {
                Reset();
                return Frame;
            }
            // A click already belongs to the foreground application. Only the
            // appearance eases out. Repeated button samples cannot restart it.
            _beforePress = Frame;
            _retractTime = 0;
            _path.Clear();
        }
        else _retractTime += dt;
        if (_retractTime >= ClickDuration)
        {
            Reset();
            return Frame;
        }
        double u = _retractTime / ClickDuration;
        double weight = 1 - u * u * (3 - 2 * u);
        var pose = _beforePress.Jelly;
        var decay = (float)(weight * weight);
        return Frame = new FinderFrame(1 + (_beforePress.Scale - 1) * weight,
            new JellyPose(pose.Lag * decay, pose.Strain * decay), true)
        {
            Retracting = true, StarOpacity = decay
        };
    }

    public FinderFrame Step(Vector2 position, double dt, double dpi, CursorSettings settings,
        bool blocked = false, bool pressed = false)
    {
        if (blocked || !settings.FinderEnabled || !double.IsFinite(dt) || dt <= 0 || dt > .18 ||
            !float.IsFinite(position.X) || !float.IsFinite(position.Y) || !double.IsFinite(dpi) || dpi <= 0)
        {
            Reset();
            return Frame;
        }

        if (pressed || Frame.Retracting) return Retract(dt);

        _time += dt;
        var point = position / (float)dpi;
        if (_tracking && (_dpi != dpi || Vector2.DistanceSquared(_previous, point) > 1200 * 1200))
            Reset();
        if (!_tracking)
        {
            _dpi = dpi;
            _tracking = true;
            _path.Clear();
            _path.Enqueue((point, _time));
            _previous = _sample = point;
        }

        var motion = point - _previous;
        var speed = motion.Length() / dt;
        _previous = point;
        // Two low-pass stages smooth sampling noise and brief zero-speed
        // reversals. The zoom response itself stays linear up to the cap.
        var mix = 1 - Math.Exp(-dt * 17);
        _speedMean += (Math.Min(speed, 12000) - _speedMean) * mix;
        _zoomSpeed += (_speedMean - _zoomSpeed) * mix;
        // Once stopped for hold/shrink, never let ordinary post-hold motion
        // overwrite the enlarged size before the spring animation runs.
        if (speed >= 145 && !_stopped) _movingSpeed = _zoomSpeed;
        _speed += (Math.Min(speed, 5000) - _speed) * (1 - Math.Exp(-dt * 24));
        // Sample motion before the follow spring. Keep an envelope of the flick
        // through reversals and the short stationary period used to confirm landing.
        var effort = Math.Clamp((_speed - 650) / 2450, 0, 1);
        effort *= 2 - effort;
        if (speed > 0)
            _drive += (effort - _drive) * (1 - Math.Exp(-dt * (effort > _drive ? 18 : 4)));
        if (speed >= 145 && _speed >= 105)
            _lastMotion = _time;

        // A long straight sweep after the first shake must not earn stars.
        // Continue checking reversals during the gesture.
        bool shaking = Detect(point);
        if (shaking && (_running && !_stopped))
        {
            if (_time - _lastShake > .30) _shakeSince = _time;
            _lastShake = _time;
        }
        if ((!_running || _stopped) && shaking)
        {
            _lastShake = _shakeSince = _time;
            if (!_running) _jelly.Reset();
            _running = true;
            _stopped = false;
            _shrinking = false;
            _dizzyTriggered = false;
            _age = _stopAge = _shrinkAge = _holdScale = 0;
            _lastMotion = _time;
            _initialScale = Frame.Scale;
            if (speed >= 145) _movingSpeed = Math.Max(_movingSpeed, _zoomSpeed);
        }
        if (!_running) return Frame;

        _age += dt;
        var limit = Math.Clamp(settings.FinderZoom, 2, 7);
        if (!_stopped && _time - _lastMotion >= .070)
        {
            _stopped = true;
            _shrinking = false;
            _stopAge = _shrinkAge = 0;
            _holdOrigin = point;
            _holdScale = Math.Max(Frame.Scale, ZoomAtSpeed(_movingSpeed, limit));
            _sample = point;
            _path.Clear();
            _path.Enqueue((point, _time));
            _releaseDrive = _drive;
        }
        if (_stopped) _stopAge += dt;
        var drive = _stopped ? _releaseDrive : _drive;
        double shrink = 0;
        if (_stopped)
        {
            if (settings.FinderHoldSeconds < 0)
            {
                if (!_shrinking)
                {
                    if (_stopAge < .06) _holdOrigin = point;
                    else if (_stopAge >= .12 &&
                        Vector2.DistanceSquared(point, _holdOrigin) >= HoldMoveThreshold * HoldMoveThreshold)
                    {
                        _shrinking = true;
                        _shrinkAge = 0;
                    }
                }
                else
                {
                    _shrinkAge += dt;
                }
                shrink = _shrinking ? _shrinkAge : 0;
            }
            else
            {
                var hold = double.IsFinite(settings.FinderHoldSeconds)
                    ? Math.Clamp(settings.FinderHoldSeconds, .30, 10) : .30;
                shrink = Math.Max(0, _stopAge - hold);
                _shrinking = shrink > 0;
                _shrinkAge = shrink;
            }
        }
        if (shrink >= .50 - .1 * drive)
        {
            _running = _stopped = _shrinking = _dizzyTriggered = false;
            _holdScale = 0;
            _jelly.Reset();
            return Frame = FinderFrame.Rest;
        }

        var size = _stopped && _holdScale > 0 ? Math.Min(_holdScale, limit) : ZoomAtSpeed(_movingSpeed, limit);
        var ramp = Math.Min(1, _age / .115);
        var scale = _initialScale + (size - _initialScale) * ramp * ramp * (3 - 2 * ramp);
        if (shrink > 0)
        {
            var rebound = (size - 1) * Spring(shrink, 12 + 5 * drive, 16 + 7 * drive);
            scale = 1 + (rebound < 0 ? .20 * Math.Tanh(rebound / .20) : rebound);
        }
        var velocity = _stopped ? Vector2.Zero : motion / (float)Math.Max(dt, .0001);
        var jelly = _jelly.Step(velocity, dt, drive, settings.FinderElasticity);
        var activeDizzy = settings.FinderStars && !_stopped && speed >= 145 &&
            _time - _shakeSince >= .80 && _time - _lastShake < .14 && _movingSpeed > 640;
        if (activeDizzy) _dizzyTriggered = true;
        var dizzyAfterglow = settings.FinderStars && _stopped && _dizzyTriggered && _stopAge < DizzyAfterglowSeconds;
        return Frame = new FinderFrame(Math.Clamp(scale, .80, limit), jelly, true)
        {
            EmitStars = activeDizzy || dizzyAfterglow,
            StarOpacity = settings.FinderStars ? 1 : 0,
            Travel = motion
        };
    }

    private static double Spring(double t, double decay, double frequency) =>
        Math.Exp(-decay * t) * (Math.Cos(frequency * t) + decay / frequency * Math.Sin(frequency * t));

    private bool Detect(Vector2 point)
    {
        while (_path.TryPeek(out var first) && _time - first.Time > Window)
            _path.Dequeue();
        // Spatial sampling suppresses pixel jitter on high polling rate mice.
        if (_path.Count > 0 && Vector2.DistanceSquared(point, _sample) < 12 * 12)
            return false;
        _path.Enqueue((point, _time));
        _sample = point;
        if (_path.Count < 6) return false;

        // Project onto the main axis of travel. A loop has substantial motion
        // perpendicular to that axis, even when its X or Y direction reverses.
        var origin = _path.Peek().Point;
        double x = 0, y = 0, xx = 0, yy = 0, xy = 0;
        foreach (var (p, _) in _path)
        {
            var v = p - origin;
            x += v.X;
            y += v.Y;
            xx += v.X * v.X;
            yy += v.Y * v.Y;
            xy += v.X * v.Y;
        }
        xx -= x * x / _path.Count;
        yy -= y * y / _path.Count;
        xy -= x * y / _path.Count;
        var spread = Math.Sqrt((xx - yy) * (xx - yy) + 4 * xy * xy);
        if (spread < .73 * (xx + yy)) return false;
        var angle = .5 * Math.Atan2(2 * xy, xx - yy);
        var axis = new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle));
        var stroke = new Stroke(0);
        float distance = 0, previous = 0;
        foreach (var (p, _) in _path)
        {
            var projection = Vector2.Dot(p - origin, axis);
            distance += Math.Abs(projection - previous);
            stroke.Add(projection);
            previous = projection;
        }
        // Four deliberate reversals keep a circle, a U-turn or a quick
        // correction across monitors from starting the effect.
        return distance >= 380 && stroke.Reversals >= 4;
    }

    private struct Stroke(float start)
    {
        private float _extreme = start;
        public int Direction { get; private set; }
        public int Reversals { get; private set; }

        public void Add(float p)
        {
            float delta = p - _extreme;
            if (Direction * delta > 0)
                _extreme = p;
            else if (Math.Abs(delta) >= 54)
            {
                if (Direction != 0) Reversals++;
                Direction = Math.Sign(delta);
                _extreme = p;
            }
        }
    }
}

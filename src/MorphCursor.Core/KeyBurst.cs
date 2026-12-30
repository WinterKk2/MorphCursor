using System.Numerics;

namespace MorphCursor.Core;

public enum KeyboardEffect
{
    Keycap,
    Symbols,
    KeyGlyph
}

public enum KeyboardHoldMode
{
    Charge,
    Repeat
}

// All renderers share this bounded set of currently visible particles.
public sealed class KeyBurst
{
    public const int Capacity = 128;
    private const float TapSpeed = 270;
    private const float MinTapSpeedFactor = 1.10f;
    private const float MaxTapSpeedFactor = 1.60f;
    public const float TrailSpeedThreshold = 330;
    public const float DefaultDrag = 6f;
    public const float ChargeDelay = .14f;
    // Speed ramps up to MaxLaunchSpeed (4000 DIP/s) around ~2s hold (SpeedCapCharge).
    // Holding further keeps speed capped while extending flight lifetime up to 3s.
    public const float SpeedCapCharge = 1.75f;
    public const float MaxCharge = 4.35f;
    public const float MaxLaunchSpeed = 4000f;
    public const float MaxFlightLifetime = 3f;
    public const float Lifetime = .54f;
    public const float MaxRadius = 124;
    public const string Symbols = "✦✧★☆♥♪♫◆◇✿✶❖☀♡♣♠";
    public const byte FirstSymbol = 0xc0;
    public readonly record struct Sprite(byte Code, float Age, Vector2 Velocity, float Tilt, byte Tint,
        KeyOrigin Source = default)
    {
        internal int HoldId { get; init; }
        public Vector2 Start { get; init; }
        public float Drag { get; init; } = DefaultDrag;
        public float FlightLifetime { get; init; } = Lifetime;
        // Local logical-DIP bounce bounds relative to Source.Center (empty when unbounded).
        public KeycapBounds Bounds { get; init; }
        public bool HasBounds => Bounds.Right > Bounds.Left + 1f && Bounds.Bottom > Bounds.Top + 1f;
        public bool Held => HoldId != 0;
        public bool Charging => Held && Age > ChargeDelay;
        public float Charge => Charging
            ? Math.Min(MaxCharge, Math.Max(0, (Age - ChargeDelay) / (InputFeedback.FullCharge - ChargeDelay))) : 0;
        public Vector2 ScreenPosition => Source.Center + Offset * Source.Scale;
        public Vector2 CurrentVelocity => Charging ? Vector2.Zero : VelocityAt(Age);
        public Vector2 RawOffsetAt(float age) => Start + Velocity * ((1 - MathF.Exp(-Drag * age)) / Drag);
        public Vector2 OffsetAt(float age) => FoldPoint(RawOffsetAt(age), out _, out _);
        public Vector2 VelocityAt(float age)
        {
            FoldPoint(RawOffsetAt(age), out var flipX, out var flipY);
            var v = Velocity * MathF.Exp(-Drag * age);
            return new Vector2(flipX ? -v.X : v.X, flipY ? -v.Y : v.Y);
        }
        public Vector2 FlightEndOffset => Held ? Offset : OffsetAt(FlightLifetime);
        public float MaxFlightRadius => Held
            ? MaxRadius
            : MathF.Max(Start.Length(), RawOffsetAt(FlightLifetime).Length());

        public void GetFlightBounds(out Vector2 min, out Vector2 max)
        {
            if (Held)
            {
                var p = Offset;
                min = Vector2.Min(Vector2.Zero, p);
                max = Vector2.Max(Vector2.Zero, p);
                return;
            }
            var rawEnd = RawOffsetAt(FlightLifetime);
            if (!HasBounds)
            {
                min = Vector2.Min(Start, rawEnd);
                max = Vector2.Max(Start, rawEnd);
                return;
            }
            var end = FoldPoint(rawEnd, out _, out _);
            AxisBounds(Start.X, rawEnd.X, end.X, Bounds.Left, Bounds.Right, out var minX, out var maxX);
            AxisBounds(Start.Y, rawEnd.Y, end.Y, Bounds.Top, Bounds.Bottom, out var minY, out var maxY);
            min = new Vector2(minX, minY);
            max = new Vector2(maxX, maxY);
        }

        private Vector2 FoldPoint(Vector2 raw, out bool flipX, out bool flipY)
        {
            if (!HasBounds)
            {
                flipX = flipY = false;
                return raw;
            }
            return new Vector2(
                FoldAxis(raw.X, Bounds.Left, Bounds.Right, out flipX),
                FoldAxis(raw.Y, Bounds.Top, Bounds.Bottom, out flipY));
        }

        private static float FoldAxis(float value, float min, float max, out bool flipped)
        {
            flipped = false;
            var span = max - min;
            if (span <= 1f || (value >= min && value <= max)) return value;
            var period = 2f * span;
            var rem = (value - min) % period;
            if (rem < 0) rem += period;
            if (rem <= span) return min + rem;
            flipped = true;
            return max - (rem - span);
        }

        private static void AxisBounds(float start, float rawEnd, float foldedEnd,
            float boundMin, float boundMax, out float min, out float max)
        {
            min = MathF.Min(start, foldedEnd);
            max = MathF.Max(start, foldedEnd);
            var span = boundMax - boundMin;
            if (rawEnd > boundMax)
            {
                max = boundMax;
                if (rawEnd - boundMax >= span) min = boundMin;
            }
            else if (rawEnd < boundMin)
            {
                min = boundMin;
                if (boundMin - rawEnd >= span) max = boundMax;
            }
        }

        // Fly out smoothly during the tap grace window so rapid taps feel
        // identical to one-shot clicks. Only holding past ChargeDelay pulls
        // back to gather charge before launching farther on release.
        public Vector2 Offset
        {
            get
            {
                if (!Held || Age <= ChargeDelay)
                    return OffsetAt(Age);
                var anchor = Velocity * ((1 - MathF.Exp(-DefaultDrag * ChargeDelay)) / DefaultDrag);
                var dir = Velocity.LengthSquared() > 1e-4f ? Vector2.Normalize(Velocity) : Vector2.UnitX;
                var visualCharge = Math.Min(1, Charge * 1.8f);
                var pull = visualCharge * visualCharge * (3 - 2 * visualCharge);
                return FoldPoint(Vector2.Lerp(anchor, dir * 18f, pull), out _, out _);
            }
        }
    }
    private readonly Sprite[] _items = new Sprite[Capacity];
    private int _count;
    private int _phase;
    public ReadOnlySpan<Sprite> Items => _items.AsSpan(0, _count);
    public bool HasNative
    {
        get
        {
            foreach (var item in Items)
                if (item.Source.Native) return true;
            return false;
        }
    }

    internal bool Has(int id)
    {
        foreach (var item in Items)
            if (item.HoldId == id) return true;
        return false;
    }

    internal void Spawn(byte code, bool random, KeyOrigin source, KeycapBounds bounds = default,
        double size = 1, int holdId = 0)
    {
        if (!Reserve()) return;
        var rng = Random.Shared;
        if (random)
        {
            int index = rng.Next(Symbols.Length);
            if (_count != 0 && _items[_count - 1].Code == FirstSymbol + index)
                index = (index + 1) % Symbols.Length;
            code = (byte)(FirstSymbol + index);
        }
        // Convert physical monitor rect into local logical-DIP bounce bounds around source.Center.
        KeycapBounds localBounds = default;
        if (bounds.Right > bounds.Left && bounds.Bottom > bounds.Top && source.Scale > 0 && !source.Native)
        {
            var inv = 1f / source.Scale;
            var margin = (float)(14 * Math.Max(0.5, size));
            var minX = MathF.Min(0f, (bounds.Left - source.Center.X) * inv + margin);
            var maxX = MathF.Max(0f, (bounds.Right - source.Center.X) * inv - margin);
            var minY = MathF.Min(0f, (bounds.Top - source.Center.Y) * inv + margin);
            var maxY = MathF.Max(0f, (bounds.Bottom - source.Center.Y) * inv - margin);
            if (maxX - minX >= 48f && maxY - minY >= 48f)
                localBounds = new KeycapBounds(minX, minY, maxX, maxY);
        }
        // One press owns one sprite. Give each default launch an organic
        // speed variation so fast particles naturally draw a subtle trail.
        var angle = -1.83f + (_phase++ % 89) * 2.3999632f;
        var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        var speed = TapSpeed * (MinTapSpeedFactor + rng.NextSingle() * (MaxTapSpeedFactor - MinTapSpeedFactor));
        var tilt = (_phase % 2 == 0 ? 1 : -1) * (24 + rng.NextSingle() * 28);
        _items[_count++] = new Sprite(code, 0, direction * speed, tilt, (byte)rng.Next(3), source)
        {
            HoldId = holdId,
            Bounds = localBounds
        };
    }

    internal bool Release(int id)
    {
        for (int i = 0; i < _count; ++i)
        {
            var seed = _items[i];
            if (seed.HoldId != id) continue;
            // Quick tap released before ChargeDelay: continue the exact
            // in-flight trajectory with zero pause or velocity jump.
            if (!seed.Charging)
            {
                _items[i] = seed with { HoldId = 0 };
                return true;
            }
            // Charged hold:
            // 1) Up to SpeedCapCharge (~2s hold), accelerate launch speed up to 4000 DIP/s.
            // 2) Beyond SpeedCapCharge, keep speed capped at 4000 DIP/s and extend flight
            //    lifetime up to 3s (with proportionally lower drag so it keeps bouncing).
            var dir = seed.Velocity.LengthSquared() > 1e-4f
                ? Vector2.Normalize(seed.Velocity) : Vector2.UnitX;
            var charge = seed.Charge;
            var speedCharge = MathF.Min(SpeedCapCharge, charge);
            var speedSq = speedCharge * speedCharge;
            var launchSpeed = MathF.Min(MaxLaunchSpeed, 450 + 150 * speedCharge + 1073.5f * speedSq);
            var extraSpeedCharge = MathF.Max(0, speedCharge - 0.5f);
            var baseLife = Lifetime + 0.51f * (extraSpeedCharge / (SpeedCapCharge - 0.5f));
            var durationCharge = MathF.Max(0, charge - SpeedCapCharge);
            var flightLife = MathF.Min(MaxFlightLifetime,
                baseLife + (MaxFlightLifetime - baseLife) * (durationCharge / (MaxCharge - SpeedCapCharge)));
            var baseDrag = DefaultDrag / (1 + 0.90f * speedSq);
            var drag = flightLife > baseLife ? baseDrag * (baseLife / flightLife) : baseDrag;
            _items[i] = seed with
            {
                Age = 0, HoldId = 0, Start = seed.Offset,
                Velocity = dir * launchSpeed,
                Drag = drag,
                FlightLifetime = flightLife
            };
            return true;
        }
        return false;
    }

    private bool Reserve()
    {
        if (_count < Capacity) return true;
        for (int i = 0; i < _count; ++i)
            if (!_items[i].Held)
            {
                RemoveAt(i);
                return true;
            }
        return false;
    }

    private void RemoveAt(int index)
    {
        --_count;
        Array.Copy(_items, index + 1, _items, index, _count - index);
        _items[_count] = default;
    }

    internal bool Step(float dt)
    {
        int live = 0;
        bool changed = false;
        for (int i = 0; i < _count; ++i)
        {
            var p = _items[i];
            var age = p.Held ? Math.Min(p.Age + dt, InputFeedback.MaxHoldSeconds) : p.Age + dt;
            changed |= age != p.Age;
            if (p.Held || age < p.FlightLifetime) _items[live++] = p with { Age = age };
        }
        Array.Clear(_items, live, _count - live);
        _count = live;
        return changed;
    }

    internal void Clear()
    {
        Array.Clear(_items, 0, _count);
        _count = 0;
    }
}

using System.Numerics;

namespace MorphCursor.Core;

public readonly record struct FinderStar(Vector2 Offset, float Radius, float Angle,
    float Opacity, int Style);

// A fixed-size emitter in cursor-local DIPs. Each star trails a fraction of
// the hand movement, so it stays visible even during a wide, fast shake.
public sealed class FinderStars
{
    private struct Particle
    {
        public Vector2 Position, Velocity;
        public float Age, Life, Radius, Turn;
        public int Style;
    }

    private readonly Particle[] _pool = new Particle[9];
    private readonly FinderStar[] _stars = new FinderStar[9];
    private int _count, _sequence;
    private double _next;
    public ReadOnlySpan<FinderStar> Visible => _stars.AsSpan(0, _count);

    public void Reset()
    {
        _count = _sequence = 0;
        _next = 0;
    }

    public void Step(FinderFrame frame, double elapsed, double cursorSize, bool arrow)
    {
        if (!frame.Active || frame.StarOpacity <= 0)
        {
            Reset();
            return;
        }
        var dt = (float)Math.Clamp(elapsed, 0, .18);
        _next -= dt;
        if (frame.EmitStars && _next <= 0)
        {
            var count = _count == 0 ? 3 : 1;
            for (int i = 0; i < count && _count < _pool.Length; i++)
                Emit((float)(cursorSize * frame.Scale), arrow);
            _next = .082;
        }
        var drag = frame.Travel * .115f;
        if (drag.LengthSquared() > 144) drag = Vector2.Normalize(drag) * 12;
        for (int i = 0; i < _count;)
        {
            ref var p = ref _pool[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                p = _pool[--_count];
                continue;
            }
            p.Position += p.Velocity * dt - drag;
            p.Velocity.Y += 85 * dt;
            p.Velocity *= MathF.Exp(-1.8f * dt);
            var distance = p.Position.Length();
            if (distance > 134) p.Position *= 134 / distance;
            float t = p.Age / p.Life;
            var pop = MathF.Sin(Math.Min(1, t / .19f) * MathF.PI / 2);
            var fade = Math.Clamp((1 - t) * 2, 0, 1);
            var size = pop * (.60f + .40f * fade) * (1 + .14f * MathF.Sin(10 * t));
            _stars[i++] = new FinderStar(p.Position, p.Radius * size, p.Turn * (t - .32f),
                pop * fade * frame.StarOpacity, p.Style);
        }
    }

    private void Emit(float scale, bool arrow)
    {
        int n = _sequence++;
        // Golden-angle spacing keeps consecutive glints apart.
        float a = -1.83f + (n % 89) * 2.3999632f;
        var direction = new Vector2(MathF.Cos(a), MathF.Sin(a));
        var center = arrow ? new Vector2(6, 8) * Math.Min(scale, 5.1f) : Vector2.Zero;
        _pool[_count++] = new Particle
        {
            Position = center + direction * Math.Clamp(7 * scale + 6, 15, 47),
            Velocity = direction * (111 + (n * 37 % 55)) - new Vector2(0, 52),
            Life = .43f + (n % 4) * .046f,
            Style = n % 3,
            Radius = n % 3 == 0 ? 9.8f : n % 3 == 1 ? 7.3f : 5.2f,
            Turn = n % 2 == 0 ? 47 : -53
        };
    }
}

using System.Numerics;

namespace MorphCursor.Core;

// Local shape coordinates. Lag moves the rear of the pointer; Strain encodes
// extension along the motion axis and compression along the perpendicular one.
public readonly record struct JellyPose(Vector2 Lag, Vector2 Strain)
{
    public float Amount => Math.Min(1, Lag.Length() + .55f * Strain.Length());

    public Vector2 WarpArrow(Vector2 point, Vector2 spine)
    {
        var length = spine.Length();
        if (length < .001f || point == Vector2.Zero) return point;
        var axis = spine / length;
        var side = new Vector2(-axis.Y, axis.X);
        var along = Vector2.Dot(point, axis);
        var across = Vector2.Dot(point, side);
        var pull = Vector2.Dot(Lag, axis);
        var lateral = Vector2.Dot(Lag, side);
        var extension = 1 + pull * (pull > 0 ? .52f : .31f);
        // Flex increases smoothly from the fixed tip towards the free end.
        var u = Math.Clamp(along / length, 0, 1);
        var bend = .24f + .76f * u * u * (3 - 2 * u);
        var stretched = along * extension;
        var bent = across / MathF.Sqrt(extension) + lateral * .67f * along * bend;
        return Squash(axis * stretched + side * bent, .21f);
    }

    public Vector2 WarpRadial(Vector2 point) => Squash(point, .42f);

    private Vector2 Squash(Vector2 point, float strength)
    {
        // Symmetric, positive-definite deformation with determinant one. A
        // round pointer therefore conserves area, including during rebound.
        var q = Strain * strength;
        var shape = new Vector2((1 + q.X) * point.X + q.Y * point.Y,
            q.Y * point.X + (1 - q.X) * point.Y);
        return shape / MathF.Sqrt(MathF.Max(.01f, 1 - q.LengthSquared()));
    }
}

internal sealed class JellyMotion
{
    private Vector2 _lag, _lagVelocity, _strain, _strainVelocity;

    internal void Reset() => _lag = _lagVelocity = _strain = _strainVelocity = Vector2.Zero;

    internal JellyPose Step(Vector2 velocity, double elapsed, double effort, int strength)
    {
        // The drive comes from actual pointer travel in logical pixels/s.
        // Limit impulsive samples without flattening lighter gestures.
        var drive = -velocity / MathF.Sqrt(velocity.LengthSquared() + 1450f * 1450f);
        float intensity = strength switch { 1 => .58f, 3 => 1.18f, _ => .92f };
        float damping = strength switch { 1 => .64f, 3 => .39f, _ => .48f };
        bool braking = velocity.LengthSquared() < 145 * 145;
        var frequency = (float)(braking ? 29 + 10 * effort : 45 + 12 * effort);

        var before = _lag;
        Integrate(ref _lag, ref _lagVelocity, drive, frequency,
            braking ? damping * .75f : damping, (float)elapsed);

        // When the hand reverses, the mass is still travelling the other
        // way. The signed strain crosses zero and briefly squashes the body.
        var mass = (before + _lag) * .5f;
        var target = new Vector2(drive.X * mass.X - drive.Y * mass.Y,
            drive.X * mass.Y + drive.Y * mass.X);
        Integrate(ref _strain, ref _strainVelocity, target,
            frequency * 1.48f, damping, (float)elapsed);
        return new JellyPose(Limit(_lag * intensity), Limit(_strain * intensity));
    }

    private static Vector2 Limit(Vector2 v) =>
        v.LengthSquared() > 1 ? Vector2.Normalize(v) : v;

    // Exact damped oscillator for each sample. No explicit Euler instability
    // during 30 Hz animation, missed frames or variable refresh intervals.
    private static void Integrate(ref Vector2 x, ref Vector2 v, Vector2 goal,
        float omega, float damping, float dt)
    {
        float decay = damping * omega;
        float w = omega * MathF.Sqrt(1 - damping * damping);
        float envelope = MathF.Exp(-decay * dt);
        float c = MathF.Cos(w * dt);
        float s = MathF.Sin(w * dt) / w;
        var offset = x - goal;
        x = goal + envelope * ((c + decay * s) * offset + s * v);
        v = envelope * ((c - decay * s) * v - omega * omega * s * offset);
    }
}

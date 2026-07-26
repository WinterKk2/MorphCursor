using System.Numerics;

namespace MorphCursor.Core;

public sealed class VisualInertia
{
    private Vector2 _amount;
    private Vector2 _velocity;

    public Vector2 Amount => _amount;

    public void Reset()
    {
        _amount = Vector2.Zero;
        _velocity = Vector2.Zero;
    }

    public Vector2 Step(
        Vector2 pointerVelocity,
        float deltaSeconds,
        double responseSpeed)
    {
        var delta = Math.Clamp(deltaSeconds, 0, 0.05f);
        if (delta <= 0)
        {
            return _amount;
        }

        var pointerSpeed = pointerVelocity.Length();
        var target = pointerSpeed < 1
            ? Vector2.Zero
            : Vector2.Normalize(pointerVelocity)
              * Math.Clamp(pointerSpeed / 1_800f, 0, 1);

        var omega = (float)Math.Clamp(responseSpeed, 1, 30);
        const float damping = 0.68f;
        var acceleration =
            (target - _amount) * (omega * omega)
            - _velocity * (2 * damping * omega);
        _velocity += acceleration * delta;
        _amount += _velocity * delta;

        var length = _amount.Length();
        if (length > 1.35f)
        {
            _amount = Vector2.Normalize(_amount) * 1.35f;
            _velocity *= 0.7f;
        }

        return _amount;
    }

    public static double ResolveLeanDegrees(
        Vector2 inertiaAmount,
        double baseHeadingDegrees = -135,
        double maximumLeanDegrees = 14)
    {
        if (inertiaAmount.LengthSquared() < 0.000001f)
        {
            return 0;
        }

        var motionDegrees =
            Math.Atan2(inertiaAmount.Y, inertiaAmount.X)
            * 180 / Math.PI;
        var difference = NormalizeDegrees(
            motionDegrees - baseHeadingDegrees);
        var directionStrength = Math.Clamp(
            inertiaAmount.Length(),
            0,
            1);
        return Math.Clamp(
            difference * 0.12,
            -maximumLeanDegrees,
            maximumLeanDegrees)
            * directionStrength;
    }

    private static double NormalizeDegrees(double degrees)
    {
        var normalized = degrees % 360;
        if (normalized > 180)
        {
            normalized -= 360;
        }
        else if (normalized < -180)
        {
            normalized += 360;
        }

        return normalized;
    }
}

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
        // The hotspot is the fixed anchor. The visual mass trails behind the
        // pointer, so the spring target points against cursor travel.
        var target = pointerSpeed < 1
            ? Vector2.Zero
            : -Vector2.Normalize(pointerVelocity)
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

    public static double ResolveAnchorSwingDegrees(
        Vector2 lagAmount,
        double maximumSwingDegrees = 7)
    {
        if (lagAmount.LengthSquared() < 0.000001f)
        {
            return 0;
        }

        var lagDirection = Vector2.Normalize(lagAmount);
        var bodyDirection = Vector2.Normalize(new Vector2(1, 1));
        var torque =
            bodyDirection.X * lagDirection.Y
            - bodyDirection.Y * lagDirection.X;
        var strength = Math.Clamp(lagAmount.Length(), 0, 1);
        return Math.Clamp(
            torque * maximumSwingDegrees * strength,
            -maximumSwingDegrees,
            maximumSwingDegrees);
    }
}

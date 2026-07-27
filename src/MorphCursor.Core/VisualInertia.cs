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

    public static Vector2 ResolveAnchoredDrag(
        Vector2 lagAmount,
        double strength,
        double maximumDragPixels = 5)
    {
        var amount = lagAmount.Length();
        var normalizedStrength = Math.Clamp(strength / 0.75, 0, 1);
        if (amount < 0.000001f || normalizedStrength < 0.000001)
        {
            return Vector2.Zero;
        }

        var dragPixels =
            Math.Clamp(amount, 0, 1)
            * Math.Sqrt(normalizedStrength)
            * Math.Clamp(maximumDragPixels, 0, 8);
        return Vector2.Normalize(lagAmount) * (float)dragPixels;
    }

    public static Vector2 ApplyAnchoredDrag(
        Vector2 point,
        Vector2 anchor,
        Vector2 dragOffset,
        float leverLength = 22)
    {
        var local = point - anchor;
        var bodyDirection = Vector2.Normalize(new Vector2(1, 1));
        var leverage =
            Vector2.Dot(local, bodyDirection)
            / Math.Max(leverLength, 1);
        return point + dragOffset * leverage;
    }
}

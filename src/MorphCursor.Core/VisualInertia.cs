using System.Numerics;

namespace MorphCursor.Core;

public sealed class VisualInertia
{
    private Vector2 _amount;
    private Vector2 _velocity;

    public Vector2 Amount => _amount;

    public bool IsSettled(float epsilon = 0.0015f) =>
        _amount.LengthSquared() < epsilon * epsilon
        && _velocity.LengthSquared() < 0.002f;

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
              * Math.Clamp(pointerSpeed / 900f, 0, 1);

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
        double maximumDragPixels = 12)
    {
        var amount = lagAmount.Length();
        // Preserve the existing response from 0 through the former 1.5×
        // ceiling, but allow the new 5× range to keep increasing amplitude.
        var normalizedStrength = Math.Clamp(
            strength / 1.5,
            0,
            5.0 / 1.5);
        if (amount < 0.000001f || normalizedStrength < 0.000001)
        {
            return Vector2.Zero;
        }

        var dragPixels =
            Math.Clamp(amount, 0, 1)
            * Math.Sqrt(normalizedStrength)
            * Math.Clamp(maximumDragPixels, 0, 16);
        return Vector2.Normalize(lagAmount) * (float)dragPixels;
    }

    /// <summary>
    /// 基于到热点真实欧氏距离的防坍缩锚定拖拽：热点绝对静止，尾部随惯性滞后并禁止越过热点或压扁坍缩。
    /// </summary>
    public static Vector2 ApplyAnchoredDrag(
        Vector2 point,
        Vector2 anchor,
        Vector2 dragOffset,
        float leverLength = 22)
    {
        var local = point - anchor;
        var distance = local.Length();
        if (distance < 0.0001f || dragOffset.LengthSquared() < 0.000001f)
        {
            return point;
        }

        var normalizedDistance = Math.Clamp(
            distance / Math.Max(leverLength, 1f),
            0f,
            1.35f);
        var leverage = MathF.Pow(normalizedDistance, 0.9f);
        var displaced = local + dragOffset * leverage;

        // 防止高强度向主体方向高速移动时，主体顶点越过热点翻转或被压缩成零厚度细线。
        var restDirection = local / distance;
        var alongRest = Vector2.Dot(displaced, restDirection);
        var perpendicular = displaced - alongRest * restDirection;
        var minimumAlong = distance * 0.48f;
        if (alongRest < minimumAlong)
        {
            alongRest = minimumAlong;
        }

        return anchor + alongRest * restDirection + perpendicular;
    }

    /// <summary>
    /// 面向圆点、圆环、十字等中心对称形态的等面积速度拉伸，360° 全方向保持对称自然。
    /// </summary>
    public static Vector2 ApplyRadialStretch(
        Vector2 point,
        Vector2 center,
        Vector2 lagAmount,
        double strength) => new RadialTransform(lagAmount, strength).Apply(point, center);

    // All contour points in a single drawing share the same axis and scales.
    public readonly struct RadialTransform
    {
        private readonly Vector2 _axis;
        private readonly float _parallelScale, _perpendicularScale;

        public RadialTransform(Vector2 lagAmount, double strength)
        {
            var amount = lagAmount.Length();
            var normalizedStrength = Math.Clamp(strength / 1.5, 0, 5.0 / 1.5);
            if (amount < 0.0001f || normalizedStrength < 0.0001) return;
            _axis = lagAmount / amount;
            var amplitude = MathF.Min(amount, 1.15f) * MathF.Sqrt((float)normalizedStrength);
            _parallelScale = 1f + Math.Clamp(amplitude * 0.20f, 0f, 0.28f);
            _perpendicularScale = 1f / MathF.Sqrt(_parallelScale);
        }

        public Vector2 Apply(Vector2 point, Vector2 center)
        {
            var local = point - center;
            if (_parallelScale == 0 || local.LengthSquared() < 0.0001f) return point;
            var parallel = Vector2.Dot(local, _axis);
            var perpendicular = local - parallel * _axis;
            return center + _axis * (parallel * _parallelScale) + perpendicular * _perpendicularScale;
        }
    }
}

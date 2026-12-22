using System.Numerics;

namespace MorphCursor.Core;

public sealed class SpringMotion
{
    private Vector2 _position;
    private Vector2 _velocity;
    private bool _initialized;

    public Vector2 Position => _position;

    public Vector2 Velocity => _velocity;

    public void Reset(Vector2 position)
    {
        _position = position;
        _velocity = Vector2.Zero;
        _initialized = true;
    }

    /// <summary>
    /// 在按键按下瞬间将弹簧视觉位置向真实热点吸附，兼顾机械落座感与点击精准度。
    /// </summary>
    public void SnapToward(
        Vector2 target,
        float positionBlend = 0.72f,
        float velocityRetention = 0.35f)
    {
        if (!_initialized)
        {
            Reset(target);
            return;
        }

        var blend = Math.Clamp(positionBlend, 0f, 1f);
        var retention = Math.Clamp(velocityRetention, 0f, 1f);
        _position = Vector2.Lerp(_position, target, blend);
        _velocity *= retention;
    }

    public bool IsSettled(
        Vector2 target,
        float positionEpsilon = 0.05f,
        float velocityEpsilon = 0.2f)
    {
        if (!_initialized)
        {
            return false;
        }

        return Vector2.DistanceSquared(_position, target)
            <= positionEpsilon * positionEpsilon
            && _velocity.LengthSquared()
            <= velocityEpsilon * velocityEpsilon;
    }

    public Vector2 Step(
        Vector2 target,
        float deltaSeconds,
        float frequency,
        float dampingRatio)
    {
        if (!_initialized || !float.IsFinite(deltaSeconds) || deltaSeconds <= 0)
        {
            Reset(target);
            return _position;
        }

        // Cap long frames so a debugger break or resume cannot launch the visual.
        var remaining = MathF.Min(deltaSeconds, 0.05f);
        const float maximumStep = 1f / 240f;

        while (remaining > 0)
        {
            var step = MathF.Min(maximumStep, remaining);
            Integrate(target, step, frequency, dampingRatio);
            remaining -= step;
        }

        return _position;
    }

    private void Integrate(
        Vector2 target,
        float deltaSeconds,
        float frequency,
        float dampingRatio)
    {
        var angularFrequency = 2f * MathF.PI * MathF.Max(1, frequency);
        var stiffness = angularFrequency * angularFrequency;
        var drag = 2f * MathF.Max(0.2f, dampingRatio) * angularFrequency;
        var acceleration = stiffness * (target - _position) - drag * _velocity;

        _velocity += acceleration * deltaSeconds;
        _position += _velocity * deltaSeconds;
    }
}

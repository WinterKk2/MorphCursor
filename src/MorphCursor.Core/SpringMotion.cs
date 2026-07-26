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

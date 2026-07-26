namespace MorphCursor.Core;

public sealed class FramePacer
{
    private long _lastCompositionTicks;
    private double _accumulatedTicks;

    public bool ShouldRender(
        long nowTicks,
        long ticksPerSecond,
        int targetRefreshRate)
    {
        var refreshRate = Math.Clamp(targetRefreshRate, 30, 240);
        var targetTicks = ticksPerSecond / (double)refreshRate;
        if (_lastCompositionTicks == 0)
        {
            _accumulatedTicks = targetTicks;
        }
        else
        {
            var compositionDelta = nowTicks - _lastCompositionTicks;
            _accumulatedTicks =
                compositionDelta > targetTicks * 4
                    ? targetTicks
                    : _accumulatedTicks + compositionDelta;
        }

        _lastCompositionTicks = nowTicks;
        var timingTolerance = targetTicks * 0.08;
        if (_accumulatedTicks + timingTolerance < targetTicks)
        {
            return false;
        }

        _accumulatedTicks = Math.Max(
            0,
            _accumulatedTicks - targetTicks);
        if (_accumulatedTicks > targetTicks * 2)
        {
            _accumulatedTicks = 0;
        }

        return true;
    }

    public void Reset()
    {
        _lastCompositionTicks = 0;
        _accumulatedTicks = 0;
    }
}

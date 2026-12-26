namespace MorphCursor.Core;

public sealed class FramePacer
{
    private long _lastCompositionTicks;
    private double _accumulatedTicks;
    private int _rate;

    public bool ShouldRender(long nowTicks, long ticksPerSecond, int targetRefreshRate)
    {
        var rate = Math.Clamp(targetRefreshRate, 30, 240);
        var target = ticksPerSecond / (double)rate;
        var elapsed = nowTicks - _lastCompositionTicks;
        _lastCompositionTicks = nowTicks;
        if (_rate != rate || elapsed < 0 || elapsed > target * 2)
        {
            _rate = rate;
            _accumulatedTicks = 0;
            return true;
        }

        _accumulatedTicks += elapsed;
        if (_accumulatedTicks < target * 0.92)
            return false;

        // Preserve the error in both directions. Rounding early callbacks
        // back to zero gradually raised the output rate on a coarse timer.
        _accumulatedTicks -= target;
        if (_accumulatedTicks > target * 0.75)
            _accumulatedTicks = 0; // Don't replay a backlog after a stall.
        return true;
    }

    // Called immediately after ShouldRender, under the same timer lock.
    public int NextDelayMilliseconds(long ticksPerSecond)
    {
        if (_rate == 0) return 1;
        var delay = 1000d / _rate - _accumulatedTicks * 1000d / ticksPerSecond;
        return Math.Max(1, (int)Math.Round(delay));
    }

    public void Reset()
    {
        _rate = 0;
        _lastCompositionTicks = 0;
        _accumulatedTicks = 0;
    }
}

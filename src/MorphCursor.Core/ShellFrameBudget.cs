using System.Diagnostics;

namespace MorphCursor.Core;

/// <summary>
/// Input is already paced. Sample whole ticks rather than running a second
/// independent timer which can reject every other frame even at equal rates.
/// </summary>
public sealed class ShellFrameBudget
{
    private int _stride, _baseStride, _rate;
    private int _wait, _expensive, _cheap;
    private long _lastFrame;

    public void Reset()
    {
        _rate = _wait = _stride = _baseStride = _expensive = _cheap = 0;
        _lastFrame = 0;
    }

    public bool Due(long now, CursorSettings settings, bool viaHelper)
    {
        var rate = settings.EffectiveRefreshRate;
        // A native frame replaces a system cursor. Keep these writes bounded.
        var limit = viaHelper ? rate : (settings.LowPowerMode || settings.CompatibilityMode) ? 30 : 90;
        int stride = (rate + limit - 1) / limit;
        if (_rate != rate || _baseStride != stride)
        {
            Reset();
            _rate = rate;
            _stride = _baseStride = stride;
        }
        else if (++_wait < _stride &&
            now - _lastFrame < Stopwatch.Frequency * _stride / rate)
        {
            return false;
        }

        _wait = 0;
        _lastFrame = now;
        return true;
    }

    public void Record(long elapsedTicks)
    {
        // Estimate how much of the producer's time would be spent drawing
        // at the base rate. Respond to sustained load, not a cold first draw.
        if (_rate == 0) return;
        double fraction = elapsedTicks * (double)_rate / (Stopwatch.Frequency * _baseStride);
        _expensive = fraction > 0.16 ? _expensive + 1 : 0;
        _cheap = fraction < 0.10 ? _cheap + 1 : 0;
        if (_expensive >= 6)
        {
            _stride = Math.Max(_baseStride, Math.Min(_rate / 30, _baseStride * 2));
            _expensive = 0;
        }
        else if (_cheap >= 12)
        {
            _stride = _baseStride;
            _cheap = 0;
        }
    }
}

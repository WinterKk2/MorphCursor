namespace MorphCursor.App.Services;

// Keep the last safe fallback while transient occlusion or a failed native
// write settles. A persistent blocker must not trigger a retry every frame.
internal sealed class FrameRetry
{
    private long _retryAt;
    private int _failures;
    internal bool Waiting => _retryAt != 0;

    internal void Block(long now)
    {
        _retryAt = now + (_failures switch { 0 => 200, 1 => 600, 2 => 1500, _ => 4000 });
        if (_failures < 3) ++_failures;
    }

    internal bool TryResume(long now)
    {
        if (!Waiting || now < _retryAt) return false;
        _retryAt = 0;
        return true;
    }

    internal void Reset()
    {
        _retryAt = 0;
        _failures = 0;
    }
}

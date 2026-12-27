namespace MorphCursor.Core;

// Stable order in the local histogram. Scroll distances are in wheel detents.
public enum MouseAction { Left, Right, Middle, X1, X2, WheelUp, WheelDown, WheelLeft, WheelRight }

public sealed partial class KeyStatistics
{
    private const int MouseCount = (int)MouseAction.WheelRight + 1;
    private const int Buttons = (int)MouseAction.WheelUp;
    private readonly long[] _mouseToday = new long[MouseCount];
    private readonly long[] _mouseAll = new long[MouseCount];
    private readonly int[] _wheelRemainders = new int[MouseCount - Buttons];
    public sealed record MouseData(bool Enabled, long[] Today, long[] All,
        Travel TodayTravel = default, Travel AllTravel = default, int FallbackDpi = 0);
    public bool MouseEnabled { get; private set; }
    public long MouseRevision { get; private set; }
    public ReadOnlySpan<long> MouseToday => _mouseToday;
    public ReadOnlySpan<long> MouseAll => _mouseAll;

    public void SetMouseEnabled(bool enabled)
    {
        if (MouseEnabled == enabled) return;
        MouseEnabled = enabled;
        ReleaseMouse();
        MarkChanged(mouse: true);
    }

    public void ReleaseMouse()
    {
        Array.Clear(_wheelRemainders);
        ForgetPointer();
        DetectedDpi = 0;
        ++MouseSession;
        ++TravelRevision;
    }

    public void ResetMouse()
    {
        Array.Clear(_mouseToday);
        Array.Clear(_mouseAll);
        TodayTravel = AllTravel = default;
        ReleaseMouse();
        MarkChanged(mouse: true);
    }

    // RAWMOUSE has one down/up flag pair per button. A packet may report
    // several changes. Ignore releases, movement and sub-detent noise.
    public void CountMouse(ushort flags, short delta, DateOnly day)
    {
        if (!MouseEnabled) return;
        SetDay(day);
        var changed = false;
        for (int i = 0; i < Buttons; i++)
        {
            if ((flags & (1 << (2 * i))) == 0) continue;
            ++_mouseToday[i];
            ++_mouseAll[i];
            changed = true;
        }
        if (delta != 0 && (flags & 0x0c00) != 0)
        {
            var direction = (flags & 0x0400) != 0
                ? (delta > 0 ? MouseAction.WheelUp : MouseAction.WheelDown)
                : (delta > 0 ? MouseAction.WheelRight : MouseAction.WheelLeft);
            int index = (int)direction;
            ref int remainder = ref _wheelRemainders[index - Buttons];
            int distance = remainder + Math.Abs((int)delta);
            int steps = distance / 120;
            remainder = distance % 120;
            _mouseToday[index] += steps;
            _mouseAll[index] += steps;
            changed |= steps != 0;
        }
        if (changed) MarkChanged(mouse: true);
    }
}

namespace MorphCursor.Core;

// Dispatcher-owned aggregates. Held keys and pointer samples are transient.
public sealed partial class KeyStatistics
{
    public const int KeyCount = 256;
    private readonly bool[] _held = new bool[KeyCount];
    private readonly long[] _today = new long[KeyCount];
    private readonly long[] _all = new long[KeyCount];
    public bool Enabled { get; private set; }
    public DateOnly Day { get; private set; }
    public long Revision { get; private set; }
    public ReadOnlySpan<long> Today => _today;
    public ReadOnlySpan<long> All => _all;
    public event Action? Changed;

    public KeyStatistics(DateOnly day) => Day = day;

    public sealed record Data(bool Enabled, DateOnly Day, long[] Today, long[] All, MouseData? Mouse = null);
    public Data Snapshot() => new(Enabled, Day, _today.ToArray(), _all.ToArray(),
        new MouseData(MouseEnabled, _mouseToday.ToArray(), _mouseAll.ToArray(), TodayTravel, AllTravel, FallbackDpi));

    public bool Restore(Data? data, DateOnly today)
    {
        if (data == null || data.Day == default || !Valid(data.Today, data.All, KeyCount) ||
            data.All[0] != 0 || data.All[255] != 0 ||
            (data.Mouse is { } m && (!Valid(m.Today, m.All, MouseCount) || !ValidTravel(m)))) return false;
        Enabled = data.Enabled;
        Day = today;
        data.All.CopyTo(_all, 0);
        if (data.Day == today) data.Today.CopyTo(_today, 0);
        else Array.Clear(_today);
        MouseEnabled = data.Mouse?.Enabled == true;
        AllTravel = data.Mouse?.AllTravel ?? default;
        TodayTravel = data.Day == today ? data.Mouse?.TodayTravel ?? default : default;
        FallbackDpi = data.Mouse?.FallbackDpi ?? 0;
        if (data.Mouse is { } mouse) mouse.All.CopyTo(_mouseAll, 0);
        else Array.Clear(_mouseAll);
        if (data.Day == today && data.Mouse != null) data.Mouse.Today.CopyTo(_mouseToday, 0);
        else Array.Clear(_mouseToday);
        ReleaseMouse();
        ReleaseHeld();
        Revision++;
        MouseRevision++;
        return true;
    }

    private static bool Valid(long[]? today, long[]? all, int size)
    {
        if (today?.Length != size || all?.Length != size) return false;
        for (int i = 0; i < size; i++)
            if (today[i] < 0 || all[i] < today[i] || all[i] >= long.MaxValue / size) return false;
        return true;
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled == Enabled) return;
        Enabled = enabled;
        ReleaseHeld();
        MarkChanged();
    }

    public void ReleaseHeld() => Array.Clear(_held);

    public void Reset()
    {
        Array.Clear(_today);
        Array.Clear(_all);
        MarkChanged();
    }

    public void SetDay(DateOnly day)
    {
        if (Day == day) return;
        Day = day;
        Array.Clear(_today);
        Array.Clear(_mouseToday);
        TodayTravel = default;
        ReleaseMouse();
        MouseRevision++;
        MarkChanged();
    }

    public void CountKey(int virtualKey, ushort flags, ushort scan, DateOnly day, bool allowed)
    {
        if (!Enabled || virtualKey is <= 0 or >= 255) return;
        int id = virtualKey switch
        {
            0x10 => scan == 0x36 ? 0xA1 : 0xA0,
            0x11 => (flags & 2) != 0 ? 0xA3 : 0xA2,
            0x12 => (flags & 2) != 0 ? 0xA5 : 0xA4,
            _ => virtualKey
        };
        var down = (flags & 1) == 0;
        if (_held[id] == down) return;
        _held[id] = down;
        if (!down || !allowed) return;
        SetDay(day);
        ++_today[id];
        ++_all[id];
        MarkChanged();
    }

    private void MarkChanged(bool mouse = false)
    {
        if (mouse) ++MouseRevision;
        else ++Revision;
        Changed?.Invoke();
    }
}

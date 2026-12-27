namespace MorphCursor.Core;

public sealed partial class KeyStatistics
{
    public readonly record struct Travel(double Pixels, double Metres);
    public Travel TodayTravel { get; private set; }
    public Travel AllTravel { get; private set; }
    public int FallbackDpi { get; private set; }
    public int DetectedDpi { get; private set; }
    public int MouseSession { get; private set; }
    public long TravelRevision { get; private set; }
    public bool HasPointerSample { get; private set; }
    private double _lastX, _lastY;

    public static bool ValidDpi(int dpi) => dpi is >= 0 and <= 99999;
    private static bool ValidTravel(MouseData m) => ValidDpi(m.FallbackDpi) &&
        m.TodayTravel.Pixels >= 0 && m.TodayTravel.Pixels <= m.AllTravel.Pixels &&
        m.TodayTravel.Metres >= 0 && m.TodayTravel.Metres <= m.AllTravel.Metres &&
        double.IsFinite(m.AllTravel.Pixels) && double.IsFinite(m.AllTravel.Metres);

    public void SetFallbackDpi(int dpi)
    {
        if (!ValidDpi(dpi) || dpi == FallbackDpi) return;
        FallbackDpi = dpi;
        ++TravelRevision;
        Changed?.Invoke();
    }

    public void SetDetectedDpi(int dpi)
    {
        if (!MouseEnabled || !ValidDpi(dpi) || DetectedDpi == dpi) return;
        DetectedDpi = dpi;
        ++TravelRevision;
    }

    public void ForgetPointer()
    {
        HasPointerSample = false;
        _lastX = _lastY = 0;
    }

    // Use the physical desktop position, never the animated tip or monitor DIPs.
    public void SamplePointer(double x, double y, DateOnly day)
    {
        if (!MouseEnabled) return;
        SetDay(day);
        if (!double.IsFinite(x) || !double.IsFinite(y)) { ForgetPointer(); return; }
        if (HasPointerSample && (x != _lastX || y != _lastY))
            AddTravel(Length(x - _lastX, y - _lastY), 0);
        _lastX = x;
        _lastY = y;
        HasPointerSample = true;
    }

    public static double Length(double x, double y) => Math.Sqrt(x * x + y * y);

    // Apply the active resolution to this segment only. Pointer acceleration,
    // desktop scaling and screen edges must not change the desk estimate.
    public void CountRelative(double counts, DateOnly day)
    {
        if (!MouseEnabled || counts <= 0 || !double.IsFinite(counts)) return;
        SetDay(day);
        int dpi = DetectedDpi != 0 ? DetectedDpi : FallbackDpi;
        if (dpi != 0) AddTravel(0, counts * .0254 / dpi);
    }

    private void AddTravel(double pixels, double metres)
    {
        TodayTravel = new(TodayTravel.Pixels + pixels, TodayTravel.Metres + metres);
        AllTravel = new(AllTravel.Pixels + pixels, AllTravel.Metres + metres);
        ++TravelRevision;
        Changed?.Invoke();
    }
}

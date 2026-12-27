using System.IO;
using System.Windows.Threading;
using MorphCursor.Core;

namespace MorphCursor.App.Interop;

// Only active while relative packets arrive for an opted-in mouse. The
// dispatcher owns counting. A worker handles bounded, infrequent USB queries.
internal sealed class MouseDpiMonitor(Dispatcher dispatcher)
{
    private KeyStatistics? _active;
    private nint _device;
    private int _session, _generation;
    private long _nextCheck;
    private bool _reading;
    private double _pending;
    private long _utcSecond = -1;
    private DateOnly _localDay;

    internal void Move(KeyStatistics stats, nint device, int dx, int dy)
    {
        if (!stats.MouseEnabled) return;
        // Many devices provide no DPI. Their screen distance is sampled
        // separately, so don't read the clock or calculate unused deltas.
        if (_nextCheck == long.MaxValue && stats.FallbackDpi == 0 &&
            _active == stats && _session == stats.MouseSession && device == _device) return;
        // Resolve the local time zone once per active second. Check the
        // UTC second on every packet so midnight still splits the stream.
        var now = DateTime.UtcNow;
        var second = now.Ticks / TimeSpan.TicksPerSecond;
        if (second != _utcSecond)
        {
            _utcSecond = second;
            _localDay = DateOnly.FromDateTime(now.ToLocalTime());
        }
        var day = _localDay;
        if (stats.Day != day) stats.SetDay(day);
        if (_active != stats || _session != stats.MouseSession || device != _device)
        {
            _active = stats;
            _session = stats.MouseSession;
            _device = device;
            ++_generation;
            _reading = false;
            _pending = 0;
            _nextCheck = LogitechDpi.Supports(device) ? 0 : long.MaxValue;
            stats.SetDetectedDpi(0);
        }
        double distance = KeyStatistics.Length(dx, dy);
        if (!_reading && Environment.TickCount64 >= _nextCheck)
        {
            _reading = true;
            _pending = distance;
            _ = ReadAsync(stats, _generation, day);
        }
        else if (_reading) _pending += distance;
        else stats.CountRelative(distance, day);
    }

    private async Task ReadAsync(KeyStatistics stats, int generation, DateOnly day)
    {
        var dpi = await Task.Run(async () =>
        {
            try
            {
                var path = LogitechDpi.FindInterface();
                return path == null ? 0 : await LogitechDpi.ReadAsync(path, CancellationToken.None);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or
                OperationCanceledException or ArgumentException or NotSupportedException)
            {
                return 0;
            }
        }).ConfigureAwait(false);
        if (dispatcher.HasShutdownStarted) return;
        _ = dispatcher.InvokeAsync(() =>
        {
            // A reply can arrive after a pause, opt-out, clear or device swap.
            if (generation != _generation || _session != stats.MouseSession || !stats.MouseEnabled) return;
            _reading = false;
            _nextCheck = Environment.TickCount64 + (dpi == 0 ? 10000 : 2000);
            stats.SetDetectedDpi(dpi);
            stats.CountRelative(_pending, day);
            _pending = 0;
        });
    }
}

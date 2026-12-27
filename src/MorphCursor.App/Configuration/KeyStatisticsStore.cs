using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using MorphCursor.Core;

namespace MorphCursor.App.Configuration;

// Per-installation preference, outside the theme files. Preview builds
// never inherit opt-in from another profile or an imported theme.
internal sealed class KeyStatisticsStore : IDisposable
{
    private readonly string _path;
    private readonly DispatcherTimer _save = new(DispatcherPriority.Background)
        { Interval = TimeSpan.FromSeconds(30) };
    private bool _dirty;
    internal KeyStatistics Counts { get; } = new(DateOnly.FromDateTime(DateTime.Now));
    internal string? Warning { get; private set; }

    internal KeyStatisticsStore(string settingsPath, string? previousStatistics = null)
    {
        _path = Path.Combine(Path.GetDirectoryName(settingsPath)!, "key-statistics.json");
        try
        {
            var source = File.Exists(_path) ? _path : previousStatistics;
            if (source != null && File.Exists(source))
            {
                if (new FileInfo(source).Length > 32_768) throw new InvalidDataException();
                var data = JsonSerializer.Deserialize<KeyStatistics.Data>(File.ReadAllBytes(source));
                if (source != _path && data != null)
                    data = data with { Enabled = false, Mouse = data.Mouse is { } m ? m with { Enabled = false } : null };
                if (!Counts.Restore(data, Counts.Day))
                    throw new InvalidDataException();
                _dirty = source != _path;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            Warning = "统计文件读取失败，统计已关闭";
        }
        _save.Tick += SaveOnTick;
        Counts.Changed += QueueSave;
        if (_dirty) Flush();
    }

    private void QueueSave()
    {
        if (_dirty) return;
        _dirty = true;
        if (!_save.IsEnabled) _save.Start();
    }

    private void SaveOnTick(object? sender, EventArgs e) => Flush();

    internal void Flush()
    {
        _save.Stop();
        if (!_dirty) return;
        var tmp = _path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllBytes(tmp, JsonSerializer.SerializeToUtf8Bytes(Counts.Snapshot()));
            File.Move(tmp, _path, overwrite: true);
            _dirty = false;
            Warning = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Warning = "统计保存失败，重启后可能恢复旧设置";
            _save.Start();
        }
    }

    public void Dispose()
    {
        Counts.Changed -= QueueSave;
        Flush();
        _save.Stop();
        _save.Tick -= SaveOnTick;
    }
}

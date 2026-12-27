using System.Diagnostics;
using System.Numerics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.App.Cursor;
using MorphCursor.App.Services;
using MorphCursor.Core;
using Point = System.Windows.Point;

namespace MorphCursor.App.Rendering;

/// <summary>
/// Render the existing WPF shapes off-screen, with the real cursor hotspot
/// fixed. The helper draws all recognized states without touching native slots.
/// </summary>
internal sealed class ShellCursorAnimator
{
    private readonly CursorSurface _surface = new();
    private readonly SpringMotion _motion = new();
    private readonly DrawingVisual _visual = new();
    private readonly DrawingGroup _shape = new();
    private bool _finding;
    private RenderTargetBitmap? _target;
    private ScaleTransform? _normalScale;
    private CursorSettings? _settings;
    private readonly ShellFrameBudget _budget = new();
    private Vector2 _lastPosition;
    private (bool Left, bool Right, bool Middle) _lastButtons;
    private uint _dpi;
    internal bool PositionOnly { get; private set; }
    private bool _pending;
    internal int ActiveId { get; private set; }

    // High stretch settings need extra headroom for the trailing end.
    private static int Extent(CursorSettings settings) => settings.VelocityStretchStrength > 1.5 ? 80 : 64;

    internal static int FrameSize(CursorSettings settings, uint dpi) =>
        SystemCursorScale.ResolveCanvasSize(settings.CursorSize, dpi) * Extent(settings) / 32;

    internal void Reset()
    {
        ActiveId = 0;
        PositionOnly = false;
        _finding = false;
        _budget.Reset();
        _pending = false;
    }

    internal static int Slot(CursorSnapshot snapshot, bool viaHelper = false)
    {
        if (!snapshot.IsVisible) return 0;
        if (!viaHelper && snapshot.State is not (CursorState.Arrow or CursorState.Link or CursorState.AppStarting))
            return 0;
        return CursorTracker.StandardId(snapshot.State);
    }

    // Keep normal rendering independent of native writes. Reuse the buffer
    // and stop issuing frames once the animation (including release) settles.
    internal bool Step(CursorSnapshot snapshot, CursorSettings settings, uint dpi,
        long now, float delta, Action<int, BitmapSource, int> present,
        FinderFrame finder = default, bool viaHelper = false)
    {
        PositionOnly = false;
        var id = Slot(snapshot, viaHelper);
        if (id == 0) return false;
        var position = new Vector2((float)snapshot.ScreenX, (float)snapshot.ScreenY);
        var first = ActiveId != id || _settings != settings || _dpi != dpi;
        if (first)
        {
            if (_settings != settings)
            {
                _surface.Configure(settings with { ShowDiagnostics = false });
                _settings = settings;
            }
            _budget.Reset();
            _surface.ResetNativeFrame(snapshot.State);
            _motion.Reset(position);
            ActiveId = id;
            _dpi = dpi;
            _pending = true;
        }

        var moved = _lastPosition != position;
        _lastPosition = position;
        var buttons = (snapshot.IsLeftButtonDown, snapshot.IsRightButtonDown, snapshot.IsMiddleButtonDown);
        // Text tilt uses velocity independently of the stretch slider.
        var stretch = settings.VelocityStretchStrength > 0.001 || snapshot.State == CursorState.Text;
        // Windows or the helper moves the hotspot. With stretch disabled, even
        // a held press can reuse its settled image throughout a drag. Never
        // skip a deferred native write, a release, the spinner, or a finder frame.
        if (!_pending && !_finding && !finder.Active && _lastButtons == buttons &&
            (!stretch || (!moved && buttons != (false, false, false) && _motion.IsSettled(position))) &&
            !_surface.IsAnimating)
        {
            PositionOnly = viaHelper && moved;
            return false;
        }
        _lastButtons = buttons;
        if (_finding && !finder.Active)
        {
            _motion.Reset(position);
            _surface.CancelFinder();
            _pending = true;
        }
        _finding = finder.Active;
        _surface.SetFinder(_finding ? finder : FinderFrame.Rest);
        if (stretch)
            _motion.Step(position, delta, (float)settings.FollowFrequency, (float)settings.DampingRatio);
        // 24 units before the hotspot allow for the centred link and dot.
        // Leave at least 40 after it so the arrow can stretch towards its tail.
        var size = FrameSize(settings, dpi);
        var hotspot = (int)Math.Round(size * 0.375);
        var scale = size / (Extent(settings) * settings.CursorSize);
        var anchor = _finding ? 0 : hotspot / scale;
        if (_finding) size = PointerChannel.MaxSide;
        _surface.UpdateCursor(new Point(anchor, anchor), snapshot.State, snapshot.IsLeftButtonDown,
            snapshot.IsRightButtonDown, snapshot.IsMiddleButtonDown, delta, _motion.Velocity, 0, 0);
        var moving = _surface.IsAnimating || (stretch && !_motion.IsSettled(position));
        _pending |= _surface.FrameChanged;
        if (!_pending || !_budget.Due(now, settings, viaHelper))
        {
            // Publishing a bitmap already wakes the helper, including on entry.
            PositionOnly = viaHelper && moved;
            return moving || _pending;
        }

        var start = Stopwatch.GetTimestamp();

        // Only the image changes. Windows continues to position it and to
        // process clicks, independently of the image update limit.
        if (_target is null || _target.PixelWidth != size)
            _target = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        else
            _target.Clear();
        using (var dc = _visual.RenderOpen())
        {
            if (_finding)
                hotspot = DrawFinder(dc, size, scale);
            else
            {
                if (_normalScale == null || _normalScale.ScaleX != scale)
                {
                    _normalScale = new ScaleTransform(scale, scale);
                    _normalScale.Freeze();
                }
                dc.PushTransform(_normalScale);
                _surface.RenderContent(dc);
                dc.Pop();
            }
        }
        _target.Render(_visual);
        present(id, _target, hotspot);
        _budget.Record(Stopwatch.GetTimestamp() - start);
        _pending = false;
        return moving;
    }

    private int DrawFinder(DrawingContext dc, int size, double scale)
    {
        // Measure the deformed shape around the real click point (0,0).
        // Both display paths accept one integer hotspot for the two axes.
        using (var shape = _shape.Open())
            _surface.RenderContent(shape, includeStars: false);
        var bounds = _shape.Bounds;
        var before = Math.Max(0, -Math.Min(bounds.Left, bounds.Top));
        var after = Math.Max(0, Math.Max(bounds.Right, bounds.Bottom));
        const int margin = 22;
        var zoom = Math.Min(scale, (size - margin - 4) / Math.Max(1, before + after));
        var hotspot = Math.Clamp(size / 2,
            Math.Max(margin, (int)Math.Ceiling(before * zoom) + 1),
            Math.Min(size - margin, size - (int)Math.Ceiling(after * zoom) - 1));

        var starScale = Math.Min(scale, 1);
        dc.PushTransform(new MatrixTransform(starScale, 0, 0, starScale, hotspot, hotspot));
        _surface.DrawStars(dc, hotspot / starScale, (size - hotspot) / starScale);
        dc.Pop();
        dc.PushTransform(new MatrixTransform(zoom, 0, 0, zoom, hotspot, hotspot));
        dc.DrawDrawing(_shape);
        dc.Pop();
        return hotspot;
    }
}

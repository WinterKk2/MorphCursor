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
    private int _normalSize, _hotspot;
    private double _scale, _anchor, _effectScale;
    internal bool PositionOnly { get; private set; }
    private bool _pending;
    internal int ActiveId { get; private set; }

    internal static int FrameSize(CursorSettings settings, uint dpi, CursorState state = CursorState.Arrow)
    {
        var canvas = SystemCursorScale.ResolveCanvasSize(settings.SizeFor(state), dpi);
        var extent = settings.VelocityStretchStrength > 1.5 ? 80 : 64;
        var side = canvas * extent / 32;
        // Pad long tails and heavy glows, keeping the glyph scale and the
        // existing per-slot animation limit independent of this extra margin.
        if (side < PointerChannel.MaxSide && settings.VelocityStretchStrength > .5 &&
            (settings.GlowStrength > 1 || settings.BaseStyle == CursorBaseStyle.WindowsArrow))
            side = Math.Min(PointerChannel.MaxSide, (canvas * (extent + 8) + 31) / 32);
        if (settings.KeyPulseEnabled && side < PointerChannel.MaxSide)
        {
            var scale = canvas / (32 * settings.SizeFor(state));
            var reserve = (int)Math.Ceiling(KeyboardLayout.ShellSide(settings) * scale);
            side = Math.Max(side, Math.Min(reserve, PointerChannel.MaxSide));
        }
        return side;
    }

    internal static KeyboardViewport KeyViewport(CursorSnapshot snapshot, CursorSettings settings, uint dpi)
    {
        var side = FrameSize(settings, dpi, snapshot.State);
        var hotspot = Hotspot(side);
        return new(snapshot.ScreenX - hotspot, snapshot.ScreenY - hotspot, 1, side);
    }

    private static int Hotspot(int side) => (int)Math.Round(side * .375);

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
        // The helper handles physical position, including vertical motion.
        // Only the horizontal spring can change the I-beam's rendered tilt.
        var text = snapshot.State == CursorState.Text;
        var target = text ? new Vector2(position.X, 0) : position;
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
            _motion.Reset(target);
            ActiveId = id;
            _dpi = dpi;
            // Slot, DPI and settings are invariant between frame resets.
            _normalSize = FrameSize(settings, dpi, snapshot.State);
            _hotspot = Hotspot(_normalSize);
            var sizeFactor = settings.SizeFor(snapshot.State);
            _scale = SystemCursorScale.ResolveCanvasSize(sizeFactor, dpi) / (32 * sizeFactor);
            _anchor = _hotspot / _scale;
            _effectScale = settings.KeyPulseEnabled
                ? Math.Min(1, _normalSize / (KeyboardLayout.ShellSide(settings) * _scale)) : 1;
            _pending = true;
        }

        // The input path has already filtered sensitive controls. Preserve
        // the same sprites on both renderers. Only raster pixels are submitted.
        var cap = snapshot.Keycap;
        if (!settings.ShowKeyLetters && cap.HasPrintable) cap = default;
        _surface.SetFeedback(snapshot.WheelPull, cap);
        var moved = _lastPosition != position;
        // Even during a keycap's still phase the bitmap must counter the
        // hotspot's movement so the cap stays at the key-down location.
        if (moved && cap.Visible) _pending = true;
        _lastPosition = position;
        var buttons = (snapshot.IsLeftButtonDown, snapshot.IsRightButtonDown, snapshot.IsMiddleButtonDown);
        // Text tilt uses velocity independently of the stretch slider.
        var stretch = settings.VelocityStretchStrength > 0.001 || text;
        // Windows or the helper moves the hotspot. With stretch disabled, even
        // a held press can reuse its settled image throughout a drag. Never
        // skip a deferred native write, a release, the spinner, or a finder frame.
        var stationaryPress = !moved && buttons != (false, false, false);
        var fixedShape = !stretch || ((text || stationaryPress) && _motion.IsSettled(target));
        if (!_pending && !_finding && !finder.Active && _lastButtons == buttons &&
            fixedShape && !_surface.IsAnimating)
        {
            PositionOnly = viaHelper && moved;
            return false;
        }
        _lastButtons = buttons;
        if (_finding && !finder.Active)
        {
            _motion.Reset(target);
            _surface.CancelFinder();
            _pending = true;
        }
        _finding = finder.Active;
        _surface.SetFinder(_finding ? finder : FinderFrame.Rest);
        if (stretch)
            _motion.Step(target, delta, (float)settings.FollowFrequency, (float)settings.DampingRatio);
        // 24 units before the hotspot allow for the centred link and dot.
        // Leave at least 40 after it so the arrow can stretch towards its tail.
        var size = _finding ? PointerChannel.MaxSide : _normalSize;
        var hotspot = _hotspot;
        var scale = _scale;
        var anchor = _finding ? 0 : _anchor;
        _surface.UpdateCursor(new Point(anchor, anchor), snapshot.State, snapshot.IsLeftButtonDown,
            snapshot.IsRightButtonDown, snapshot.IsMiddleButtonDown, delta, _motion.Velocity, 0, 0);
        var moving = _surface.IsAnimating || (stretch && !_motion.IsSettled(target));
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
                _surface.RenderContent(dc, keycapScale: _effectScale,
                    viewport: new KeyboardViewport(position.X - hotspot, position.Y - hotspot, scale, size));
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

        if (_surface.HasStars)
        {
            var starScale = Math.Min(scale, 1);
            dc.PushTransform(new MatrixTransform(starScale, 0, 0, starScale, hotspot, hotspot));
            _surface.DrawStars(dc, hotspot / starScale, (size - hotspot) / starScale);
            dc.Pop();
        }
        dc.PushTransform(new MatrixTransform(zoom, 0, 0, zoom, hotspot, hotspot));
        dc.DrawDrawing(_shape);
        dc.Pop();
        return hotspot;
    }
}

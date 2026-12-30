using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using MorphCursor.App.Interop;
using MorphCursor.Core;
using Color = System.Windows.Media.Color;

namespace MorphCursor.App.Rendering;

// Small stationary surfaces, independent of the moving cursor HWND. Nearby
// keystrokes share a surface. A jump to another monitor never expands a
// bitmap across both displays or moves an existing particle.
internal sealed class KeyboardLayers : IDisposable
{
    private readonly List<Layer> _layers = [];
    private readonly KeycapRenderer _renderer = new();
    private bool _active;
    private bool _excludeFromCapture = true;
    private (KeycapFrame, double, Color, KeyboardViewport) _lastCap;

    internal void SetExcludeFromCapture(bool exclude)
    {
        if (_excludeFromCapture == exclude) return;
        _excludeFromCapture = exclude;
        foreach (var layer in _layers) layer.SetExcludeFromCapture(exclude);
    }

    internal void Present(KeycapFrame frame, KeyboardViewport native, nint cursor, CursorSettings settings, Color color)
    {
        var burst = frame.Burst;
        if (!frame.Visible)
        {
            Clear();
            return;
        }

        // Press depth and charge changes are tracked by the frame revision.
        if (burst == null && frame.Age is >= .115f and <= .275f) frame = frame with { Age = .12f };
        var current = (frame, burst == null ? settings.KeycapSize : settings.KeyGlyphSize, color, native);
        if (_lastCap == current) return;
        _lastCap = current;

        try
        {
            if (burst == null)
            {
                var radius = KeyboardLayout.Radius(settings);
                if (frame.Caps is { } caps)
                {
                    foreach (var item in caps.Items) DrawCap(item, radius, native, cursor, settings.KeycapSize, color);
                }
                else DrawCap(frame, radius, native, cursor, settings.KeycapSize, color);
                return;
            }
            foreach (var sprite in burst.Items)
            {
                var source = sprite.Source;
                if (source.Scale <= 0 || native.Owns(sprite)) continue;
                var layer = FindBurstLayer(sprite, cursor, settings);
                _active = true;
                var dc = layer.Frame ??= layer.Visual.RenderOpen();
                _renderer.DrawLocated(dc, sprite, layer.Viewport, settings.KeyGlyphSize, color);
            }
        }
        finally
        {
            for (int i = _layers.Count - 1; i >= 0; --i)
            {
                var layer = _layers[i];
                if (layer.Frame != null) layer.EndFrame();
                else Retire(i);
            }
        }
    }

    private void DrawCap(KeycapFrame item, double radius, KeyboardViewport native, nint cursor, double size, Color color)
    {
        if (item.Source.Scale <= 0 || native.Owns(item, size)) return;
        // While held, the keycap stays compressed in place (Lift == 0) — keep a
        // stationary layer so growing charge never reallocates or flashes the HWND.
        // Once released, PeakLift is fixed and a single vertical corridor is sized.
        Layer layer;
        if (item.Held)
        {
            layer = FindLayer(item.Source, cursor, radius);
        }
        else
        {
            var peakLift = Math.Max(KeycapFrame.MaxLift, item.PeakLift);
            var extra = (float)(Math.Max(0, peakLift - item.Target.Y + 26 - 102) * size);
            if (extra <= 80f)
            {
                var halfExtra = extra / 2f;
                var origin = item.Source with
                {
                    Center = item.Source.Center - new System.Numerics.Vector2(0, halfExtra * item.Source.Scale)
                };
                layer = FindLayer(origin, cursor, radius + halfExtra);
            }
            else
            {
                var scale = item.Source.Scale;
                var padX = (int)Math.Ceiling((radius + 48) * scale);
                var padDown = (int)Math.Ceiling((radius + 48) * scale);
                var padUp = (int)Math.Ceiling((peakLift - item.Target.Y + 64) * size * scale);
                int cx = (int)Math.Round(item.Source.Center.X);
                int cy = (int)Math.Round(item.Source.Center.Y);
                layer = FindBoundsLayer(cx - padX, cy - padUp, cx + padX, cy + padDown,
                    item.Source.Center, cursor);
            }
        }
        _active = true;
        var dc = layer.Frame ??= layer.Visual.RenderOpen();
        _renderer.DrawLocated(dc, item, layer.Viewport, size, color);
    }

    private Layer FindBurstLayer(KeyBurst.Sprite sprite, nint cursor, CursorSettings settings)
    {
        var source = sprite.Source;
        var baseRadius = KeyboardLayout.Radius(settings);
        if (sprite.Held || sprite.MaxFlightRadius <= baseRadius)
            return FindLayer(source, cursor, Math.Max(baseRadius, sprite.MaxFlightRadius + 24 * settings.KeyGlyphSize));

        // Wrap the exact flight path (including any monitor-edge bounces) plus
        // debris padding so sprites bounce cleanly inside the monitor without clipping.
        var scale = source.Scale;
        sprite.GetFlightBounds(out var minOff, out var maxOff);
        var pad = (int)Math.Ceiling((54 + 28 * settings.KeyGlyphSize) * scale);
        int left = (int)Math.Floor(source.Center.X + minOff.X * scale) - pad;
        int top = (int)Math.Floor(source.Center.Y + minOff.Y * scale) - pad;
        int right = (int)Math.Ceiling(source.Center.X + maxOff.X * scale) + pad;
        int bottom = (int)Math.Ceiling(source.Center.Y + maxOff.Y * scale) + pad;
        return FindBoundsLayer(left, top, right, bottom, source.Center, cursor);
    }

    private Layer FindBoundsLayer(int left, int top, int right, int bottom,
        System.Numerics.Vector2 anchor, nint cursor)
    {
        ClipToMonitor(ref left, ref top, ref right, ref bottom, anchor);
        Layer? idle = null;
        foreach (var layer in _layers)
        {
            if (!layer.Visible) idle = layer;
            else if (layer.ContainsBounds(left, top, right, bottom)) return layer;
        }
        if (idle == null)
        {
            idle = new Layer();
            _layers.Add(idle);
        }
        idle.PlaceRect(left, top, right - left, bottom - top, cursor, _excludeFromCapture);
        return idle;
    }

    private static void ClipToMonitor(ref int left, ref int top, ref int right, ref int bottom,
        System.Numerics.Vector2 anchor)
    {
        const int edgeMargin = 40;
        const int maxSpan = 4096;
        var pt = new NativeMethods.Point { X = (int)Math.Round(anchor.X), Y = (int)Math.Round(anchor.Y) };
        var monitor = NativeMethods.MonitorFromPoint(pt, NativeMethods.MonitorDefaultToNearest);
        if (monitor != 0)
        {
            var info = new NativeMethods.MonitorInfo { Size = Marshal.SizeOf<NativeMethods.MonitorInfo>() };
            if (NativeMethods.GetMonitorInfo(monitor, ref info))
            {
                left = Math.Max(left, info.MonitorBounds.Left - edgeMargin);
                top = Math.Max(top, info.MonitorBounds.Top - edgeMargin);
                right = Math.Min(right, info.MonitorBounds.Right + edgeMargin);
                bottom = Math.Min(bottom, info.MonitorBounds.Bottom + edgeMargin);
            }
        }
        int cx = pt.X;
        int cy = pt.Y;
        if (right - left > maxSpan)
        {
            left = Math.Clamp(left, cx - maxSpan, cx);
            right = left + maxSpan;
        }
        if (bottom - top > maxSpan)
        {
            top = Math.Clamp(top, cy - maxSpan, cy);
            bottom = top + maxSpan;
        }
        if (right <= left + 32) { left = cx - 64; right = cx + 64; }
        if (bottom <= top + 32) { top = cy - 64; bottom = cy + 64; }
    }

    private Layer FindLayer(KeyOrigin source, nint cursor, double radius)
    {
        Layer? idle = null;
        foreach (var layer in _layers)
        {
            if (!layer.Visible) idle = layer;
            else if (layer.Contains(source, radius)) return layer;
        }
        if (idle == null)
        {
            idle = new Layer();
            _layers.Add(idle);
        }
        idle.Place(source, cursor, radius, _excludeFromCapture);
        return idle;
    }

    // Retain a single hidden surface for the next keystroke. Release all
    // other backing stores as soon as the last particle in them expires.
    private void Retire(int i)
    {
        var layer = _layers[i];
        if (i == 0) layer.Hide();
        else
        {
            layer.Dispose();
            _layers.RemoveAt(i);
        }
    }

    internal void Clear()
    {
        _lastCap = default;
        if (!_active) return;
        for (int i = _layers.Count - 1; i >= 0; --i) Retire(i);
        _renderer.Clear();
        _active = false;
    }

    public void Dispose()
    {
        foreach (var layer in _layers) layer.Dispose();
        _layers.Clear();
        _renderer.Clear();
        _lastCap = default;
        _active = false;
    }

    private sealed class Layer : IDisposable
    {
        private const uint ShowWindow = 0x40, HideWindow = 0x80, NoZOrder = 4;
        private const uint Passive = NativeMethods.SwpNoActivate | NativeMethods.SwpNoOwnerZOrder;
        private HwndSource? _source;
        private int _width;
        private int _height;
        internal readonly DrawingVisual Visual = new();
        internal DrawingContext? Frame;
        internal KeyboardViewport Viewport;
        internal bool Visible { get; private set; }

        internal bool Contains(KeyOrigin origin, double radius)
        {
            var margin = radius * origin.Scale;
            var x = origin.Center.X - Viewport.Left;
            var y = origin.Center.Y - Viewport.Top;
            return x >= margin && y >= margin && x <= _width - margin && y <= _height - margin;
        }

        internal bool ContainsBounds(int left, int top, int right, int bottom) =>
            left >= Viewport.Left && top >= Viewport.Top &&
            right <= Viewport.Left + _width && bottom <= Viewport.Top + _height;

        internal void Place(KeyOrigin origin, nint cursor, double radius, bool excludeFromCapture)
        {
            var half = Math.Min(1024, (int)Math.Ceiling((radius + 48) * origin.Scale));
            var left = (int)Math.Round(origin.Center.X) - half;
            var top = (int)Math.Round(origin.Center.Y) - half;
            PlaceRect(left, top, 2 * half, 2 * half, cursor, excludeFromCapture);
        }

        internal void PlaceRect(int left, int top, int width, int height, nint cursor, bool excludeFromCapture)
        {
            _width = width;
            _height = height;
            if (_source == null)
            {
                var p = new HwndSourceParameters("MorphCursor keyboard effects", _width, _height)
                {
                    WindowStyle = unchecked((int)NativeMethods.WsPopup),
                    ExtendedWindowStyle = (int)(NativeMethods.WsExTransparent | NativeMethods.WsExTopmost |
                        NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow | NativeMethods.WsExLayered),
                    PositionX = left, PositionY = top, UsesPerPixelOpacity = true
                };
                _source = new HwndSource(p) { RootVisual = Visual };
                NativeMethods.TrySetExcludeFromCapture(_source.Handle, excludeFromCapture);
            }
            // Immediately below the arrow. Never activate, take input or
            // change the size, position or hotspot of the pointer itself.
            if (!NativeMethods.SetWindowPos(_source.Handle, cursor, left, top, _width, _height, Passive | ShowWindow))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            Visible = true;
            if (NativeMethods.GetWindowRect(_source.Handle, out var rect))
            {
                // A reused HWND can accept a suggested WM_DPICHANGED rect
                // during the first move. Reassert the physical-pixel bounds
                // once the new monitor has taken effect.
                if (rect.Left != left || rect.Top != top || rect.Right - left != _width || rect.Bottom - top != _height)
                    if (!NativeMethods.SetWindowPos(_source.Handle, cursor, left, top, _width, _height, Passive))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            Viewport = new KeyboardViewport(left, top, _source.CompositionTarget.TransformToDevice.M11);
        }

        internal void EndFrame()
        {
            var dc = Frame;
            Frame = null;
            dc?.Close();
        }

        internal void SetExcludeFromCapture(bool exclude)
        {
            if (_source != null) NativeMethods.TrySetExcludeFromCapture(_source.Handle, exclude);
        }

        internal void Hide()
        {
            if (!Visible || _source == null) return;
            NativeMethods.SetWindowPos(_source.Handle, 0, 0, 0, 0, 0,
                Passive | NoZOrder | NativeMethods.SwpNoSize | NativeMethods.SwpNoMove | HideWindow);
            using var clear = Visual.RenderOpen();
            Visible = false;
        }

        public void Dispose()
        {
            EndFrame();
            _source?.Dispose();
            _source = null;
        }
    }
}

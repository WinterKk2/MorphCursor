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
    private (KeycapFrame, double, Color, KeyboardViewport) _lastCap;

    internal void Present(KeycapFrame frame, KeyboardViewport native, nint cursor, CursorSettings settings, Color color)
    {
        var burst = frame.Burst;
        if (!frame.Visible)
        {
            Clear();
            return;
        }

        if (burst == null)
        {
            // The hold phase is static even when the pointer is moving.
            if (frame.Age is >= .115f and <= .275f) frame = frame with { Age = .12f };
            var current = (frame, settings.KeycapSize, color, native);
            if (_lastCap == current) return;
            _lastCap = current;
        }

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
                var layer = FindLayer(source, cursor, 112);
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
        var layer = FindLayer(item.Source, cursor, radius);
        _active = true;
        var dc = layer.Frame ??= layer.Visual.RenderOpen();
        _renderer.DrawLocated(dc, item, layer.Viewport, size, color);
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
        idle.Place(source, cursor, radius);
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
        private int _side;
        internal readonly DrawingVisual Visual = new();
        internal DrawingContext? Frame;
        internal KeyboardViewport Viewport;
        internal bool Visible { get; private set; }

        internal bool Contains(KeyOrigin origin, double radius)
        {
            var margin = radius * origin.Scale;
            var x = origin.Center.X - Viewport.Left;
            var y = origin.Center.Y - Viewport.Top;
            return x >= margin && y >= margin && x <= _side - margin && y <= _side - margin;
        }

        internal void Place(KeyOrigin origin, nint cursor, double radius)
        {
            var half = (int)Math.Ceiling((radius + 48) * origin.Scale);
            var left = (int)Math.Round(origin.Center.X) - half;
            var top = (int)Math.Round(origin.Center.Y) - half;
            _side = 2 * half;
            if (_source == null)
            {
                var p = new HwndSourceParameters("MorphCursor keyboard effects", _side, _side)
                {
                    WindowStyle = unchecked((int)NativeMethods.WsPopup),
                    ExtendedWindowStyle = (int)(NativeMethods.WsExTransparent | NativeMethods.WsExTopmost |
                        NativeMethods.WsExNoActivate | NativeMethods.WsExToolWindow | NativeMethods.WsExLayered),
                    PositionX = left, PositionY = top, UsesPerPixelOpacity = true
                };
                _source = new HwndSource(p) { RootVisual = Visual };
            }
            // Immediately below the arrow. Never activate, take input or
            // change the size, position or hotspot of the pointer itself.
            if (!NativeMethods.SetWindowPos(_source.Handle, cursor, left, top, _side, _side, Passive | ShowWindow))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            Visible = true;
            if (NativeMethods.GetWindowRect(_source.Handle, out var rect))
            {
                // A reused HWND can accept a suggested WM_DPICHANGED rect
                // during the first move. Reassert the physical-pixel bounds
                // once the new monitor has taken effect.
                if (rect.Left != left || rect.Top != top || rect.Right - left != _side || rect.Bottom - top != _side)
                    if (!NativeMethods.SetWindowPos(_source.Handle, cursor, left, top, _side, _side, Passive))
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

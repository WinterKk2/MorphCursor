using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.Core;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using FlowDirection = System.Windows.FlowDirection;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace MorphCursor.App.Rendering;

// Absolute screen coordinates of the top-left corner of a drawing surface.
internal readonly record struct KeyboardViewport(double Left, double Top, double PixelsPerDip, int Side = 0)
{
    // Assign each sprite to exactly one surface. A newly opened shell window
    // can cover an existing desktop cap, and a moving native bitmap can leave
    // an earlier emission behind. Neither change starts a new animation.
    internal bool Owns(KeycapFrame cap, double size) =>
        Contains(cap.Source, cap.Source.Center + (cap.Target - new System.Numerics.Vector2(0, cap.Lift)) * (float)(size * cap.Source.Scale));

    internal bool Owns(KeyBurst.Sprite sprite) => Contains(sprite.Source, sprite.ScreenPosition);

    private bool Contains(KeyOrigin source, System.Numerics.Vector2 point) =>
        Side == 0 ? PixelsPerDip > 0 && source.Native :
        point.X >= Left && point.X < Left + Side && point.Y >= Top && point.Y < Top + Side;

    internal Point Project(System.Numerics.Vector2 at) =>
        new((at.X - Left) / PixelsPerDip, (at.Y - Top) / PixelsPerDip);
}

internal sealed class KeycapRenderer
{
    private static readonly Typeface Face = new(new FontFamily("Segoe UI, Segoe UI Symbol"),
        FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Geometry[] FragmentShapes = BuildFragmentShapes();
    private Dictionary<byte, (DrawingGroup Art, double Width)>? _caps;
    private Color _accent;
    private Dictionary<int, GlyphArt>? _glyphs;
    private Color _glyphAccent;
    private FragmentPalette? _fragments;

    private static Geometry[] BuildFragmentShapes()
    {
        // 0: faceted diamond shard
        var diamond = new StreamGeometry();
        using (var ctx = diamond.Open())
        {
            ctx.BeginFigure(new Point(0, -1.15), true, true);
            ctx.LineTo(new Point(0.72, 0), false, true);
            ctx.LineTo(new Point(0, 1.15), false, true);
            ctx.LineTo(new Point(-0.72, 0), false, true);
        }
        diamond.Freeze();

        // 1: 4-point sparkle chip (pure polygon so affine bounds stay exact across DPI scales)
        var spark = new StreamGeometry();
        using (var ctx = spark.Open())
        {
            ctx.BeginFigure(new Point(0, -1.2), true, true);
            ctx.LineTo(new Point(0.28, -0.28), false, true);
            ctx.LineTo(new Point(1.2, 0), false, true);
            ctx.LineTo(new Point(0.28, 0.28), false, true);
            ctx.LineTo(new Point(0, 1.2), false, true);
            ctx.LineTo(new Point(-0.28, 0.28), false, true);
            ctx.LineTo(new Point(-1.2, 0), false, true);
            ctx.LineTo(new Point(-0.28, -0.28), false, true);
        }
        spark.Freeze();

        // 2: tiny angled polygonal flake
        var flake = new StreamGeometry();
        using (var ctx = flake.Open())
        {
            ctx.BeginFigure(new Point(-0.85, -0.55), true, true);
            ctx.LineTo(new Point(0.95, -0.25), false, true);
            ctx.LineTo(new Point(0.45, 0.85), false, true);
            ctx.LineTo(new Point(-0.65, 0.65), false, true);
        }
        flake.Freeze();

        return [diamond, spark, flake];
    }

    private sealed class FragmentPalette
    {
        private const int Levels = 16;
        private readonly Brush[,] _fills = new Brush[3, Levels];
        private readonly Pen[] _outlines = new Pen[Levels];

        internal FragmentPalette(Color accent)
        {
            Color[] colors =
            [
                Color.FromRgb(255, 212, 86),
                Color.FromRgb(255, 246, 206),
                Color.FromRgb(accent.R, accent.G, accent.B)
            ];
            for (int l = 0; l < Levels; l++)
            {
                var alpha = (byte)Math.Round(245d * (l + 1) / Levels);
                for (int t = 0; t < 3; t++)
                {
                    var c = colors[t];
                    var b = new SolidColorBrush(Color.FromArgb(alpha, c.R, c.G, c.B));
                    b.Freeze();
                    _fills[t, l] = b;
                }
                var ink = new SolidColorBrush(Color.FromArgb((byte)(alpha * 0.72), 44, 39, 58));
                ink.Freeze();
                var pen = new Pen(ink, 0.34) { LineJoin = PenLineJoin.Bevel };
                pen.Freeze();
                _outlines[l] = pen;
            }
        }

        internal (Brush Fill, Pen Outline) Get(int tint, double opacity)
        {
            var level = Math.Clamp((int)Math.Round(opacity * Levels) - 1, 0, Levels - 1);
            return (_fills[tint % 3, level], _outlines[level]);
        }
    }

    public void Clear()
    {
        _caps?.Clear();
        _glyphs?.Clear();
        _fragments = null;
    }

    public void Draw(DrawingContext dc, KeycapFrame key, Point at, double scale, Color accent)
    {
        if (!key.Visible) return;
        if (key.Caps is { } caps)
        {
            foreach (var cap in caps.Items) Draw(dc, cap, at, scale, accent);
            return;
        }
        _caps ??= new();
        if (_accent != accent)
        {
            _caps.Clear();
            _accent = accent;
        }
        if (!_caps.TryGetValue(key.Code, out var face))
            _caps[key.Code] = face = Build(key, accent);

        var t = key.Age;
        var enter = Math.Clamp(t / .115, 0, 1);
        var exit = Math.Clamp((t - .275) / (KeycapFrame.Lifetime - .275), 0, 1);
        var rise = 1 - (1 - enter) * (1 - enter) * (1 - enter);
        var bounce = Math.Sin(enter * Math.PI);
        var fade = exit * exit * (3 - 2 * exit);
        var size = scale * (.55 + .45 * rise + .13 * bounce - .14 * fade);
        var x = key.Target.X * (.29 + .71 * rise + .055 * exit);
        var y = key.Target.Y * (.29 + .71 * rise + .055 * exit) - 4 * bounce - 3 * exit;
        if (key.Target == default)
        {
            // Single, unpositioned samples from render tools.
            x = (key.Left ? -1 : 1) * (7 + face.Width / 2 + 6 * rise + 3 * exit);
            y = (key.Below ? 1 : -1) * (10 + 15 * rise + 6 * bounce + 10 * exit);
        }
        var matrix = Matrix.Identity;
        var depth = key.Depression * key.Depression * (3 - 2 * key.Depression);
        matrix.Scale(size * (1 - .06 * depth), size * (1 - .24 * depth));
        y += 3 * depth - key.Lift;
        // Gentle tremor while deeply charged so holding feels responsive without flicker.
        if (key.Held && key.Charge > .22f)
        {
            var tremor = Math.Min(1.35, (key.Charge - .22) * .9);
            x += Math.Sin(key.PressTime * 46) * tremor;
            y += Math.Cos(key.PressTime * 37) * tremor * .3;
        }
        var kick = (key.Revision & 1) == 0 ? -10 : 10;
        matrix.Rotate((x < 0 ? -1 : 1) * (kick * (1 - enter) + 4 * bounce + 3 * exit));
        matrix.Translate(at.X + x * scale, at.Y + y * scale);
        var transform = new MatrixTransform(matrix);
        transform.Freeze();
        if (fade > 0) dc.PushOpacity(1 - fade);
        dc.PushTransform(transform);
        dc.DrawDrawing(face.Art);
        dc.Pop();
        if (fade > 0) dc.Pop();
    }

    internal void DrawBurst(DrawingContext dc, KeycapFrame frame, Point at, double scale,
        double glyphSize, Color accent, double distance, KeyboardViewport viewport = default)
    {
        if (frame.Burst is not { } burst) return;
        foreach (var sprite in burst.Items)
        {
            if (sprite.Source.Scale > 0 && viewport.PixelsPerDip > 0)
            {
                if (viewport.Owns(sprite)) DrawLocated(dc, sprite, viewport, glyphSize, accent);
                continue;
            }
            var offset = sprite.Offset;
            var coordScale = distance * scale;
            var position = new Point(at.X + coordScale * offset.X, at.Y + coordScale * offset.Y);
            DrawGlyph(dc, sprite, position, glyphSize * scale, coordScale, accent);
        }
    }

    internal void DrawLocated(DrawingContext dc, KeyBurst.Sprite sprite, KeyboardViewport viewport,
        double glyphSize, Color accent)
    {
        var coordScale = sprite.Source.Scale / viewport.PixelsPerDip;
        DrawGlyph(dc, sprite, viewport.Project(sprite.ScreenPosition),
            glyphSize * coordScale, coordScale, accent);
    }

    internal void DrawLocated(DrawingContext dc, KeycapFrame cap, KeyboardViewport viewport,
        double keycapSize, Color accent, bool nativeOnly = false)
    {
        if (cap.Caps is { } caps)
        {
            foreach (var item in caps.Items)
                if (!nativeOnly || viewport.Owns(item, keycapSize))
                    DrawLocated(dc, item, viewport, keycapSize, accent);
            return;
        }
        Draw(dc, cap, viewport.Project(cap.Source.Center),
            keycapSize * cap.Source.Scale / viewport.PixelsPerDip, accent);
    }

    private void DrawGlyph(DrawingContext dc, KeyBurst.Sprite sprite, Point position, double size,
        double coordScale, Color accent)
    {
        var charging = sprite.Charging;
        var progress = charging ? KeyBurst.ChargeDelay / KeyBurst.Lifetime : sprite.Age / sprite.FlightLifetime;
        var fadeWindow = charging ? 0.5 : Math.Min(0.5, 0.45 / Math.Max(KeyBurst.Lifetime, sprite.FlightLifetime));
        var fade = Math.Clamp((1 - progress) / fadeWindow, 0, 1);
        var flightZoom = (.6 + .4 * fade) * (1 + .14 * Math.Sin(10 * progress));
        var zoom = size * (charging ? flightZoom * (1 + .52 * Math.Tanh(sprite.Charge * .9)) : flightZoom);
        var alpha = (int)Math.Round(23 * fade);
        if (alpha == 0) return;
        _glyphs ??= new();
        if (_glyphAccent != accent)
        {
            _glyphs.Clear();
            _glyphAccent = accent;
            _fragments = null;
        }
        if (!charging)
            DrawShedFragments(dc, sprite, position, size, coordScale, accent);
        int id = sprite.Code | (sprite.Tint << 8);
        if (!_glyphs.TryGetValue(id, out var glyph))
            _glyphs[id] = glyph = new GlyphArt(sprite, accent);
        var drawPos = position;
        if (charging && sprite.Charge > .18f)
        {
            var tremor = Math.Min(2.4, (sprite.Charge - .18) * 1.45) * size;
            drawPos = new Point(
                position.X + Math.Sin(sprite.Age * 72 + sprite.Code) * tremor,
                position.Y + Math.Cos(sprite.Age * 61 + sprite.Tint * 2) * tremor);
        }
        var m = Matrix.Identity;
        m.Scale(zoom, zoom);
        m.Rotate(sprite.Tilt * (progress - .32));
        m.Translate(drawPos.X, drawPos.Y);
        var transform = new MatrixTransform(m);
        transform.Freeze();
        dc.PushTransform(transform);
        dc.DrawRectangle(glyph.Brush(alpha), null, new Rect(-13, -13, 26, 26));
        dc.Pop();
    }

    private void DrawShedFragments(DrawingContext dc, KeyBurst.Sprite sprite, Point currentPos,
        double size, double coordScale, Color accent)
    {
        var initialSpeed = sprite.Velocity.Length();
        if (initialSpeed <= KeyBurst.TrailSpeedThreshold || sprite.Age <= 0.015f) return;

        // Time window during which the glyph was fast enough to shed debris.
        var dragRate = sprite.Drag;
        var maxEmitTime = Math.Min(sprite.Age,
            MathF.Log(initialSpeed / KeyBurst.TrailSpeedThreshold) / dragRate);
        if (maxEmitTime <= 0.01f) return;

        _fragments ??= new FragmentPalette(accent);
        var currentOffset = sprite.Offset;
        uint baseHash = (uint)(sprite.Code * 73856093 ^ (int)(sprite.Tilt * 1000) * 19349663 ^ sprite.Tint * 83492791);

        // Slide over the currently live emission window so long high-speed flights
        // keep shedding detached sparkling debris along both pre- and post-bounce segments.
        const float step = 0.022f;
        const float maxFragLife = 0.40f;
        float minEmitTime = Math.Max(0.012f, sprite.Age - maxFragLife);
        int firstK = Math.Max(0, (int)MathF.Floor((minEmitTime - 0.012f) / step));
        int lastK = Math.Min(firstK + 22, (int)MathF.Floor((maxEmitTime - 0.012f) / step));
        for (int k = firstK; k <= lastK; k++)
        {
            uint h = Hash(baseHash + (uint)(k * 2654435761u));
            float jitterT = ((h & 0xFF) / 255f - 0.5f) * 0.011f;
            float emitTime = Math.Clamp(0.012f + k * step + jitterT, 0.008f, maxEmitTime);
            float dt = sprite.Age - emitTime;
            float life = 0.25f + (((h >> 8) & 0xFF) / 255f) * 0.14f;
            if (dt <= 0.005f || dt >= life) continue;

            float u = dt / life;
            double opacity = (1 - u) * (1 - u) * Math.Min(1, dt / 0.025);
            if (opacity < 0.05) continue;

            // Exact position and direction along the glyph's historical (possibly bounced) path.
            var emitOffset = sprite.OffsetAt(emitTime);
            var emitVelocity = sprite.VelocityAt(emitTime);
            var speedAtEmit = emitVelocity.Length();
            if (speedAtEmit <= KeyBurst.TrailSpeedThreshold) continue;
            var dir = emitVelocity / speedAtEmit;
            var perp = new System.Numerics.Vector2(-dir.Y, dir.X);
            float sideSign = ((h >> 16) & 1) == 0 ? 1f : -1f;
            float lateral = sideSign * (14f + (((h >> 17) & 0x7F) / 127f) * 26f);
            float carry = 0.12f * speedAtEmit;
            float drag = (1 - MathF.Exp(-4.5f * dt)) / 4.5f;
            var shedOffset = emitOffset
                + dir * (carry * drag)
                + perp * (lateral * drag + sideSign * (2.5f + ((h >> 24) & 3)))
                + new System.Numerics.Vector2(0, 26f * dt * dt);

            var rel = shedOffset - currentOffset;
            double px = currentPos.X + rel.X * coordScale;
            double py = currentPos.Y + rel.Y * coordScale;

            float speedBoost = Math.Clamp((speedAtEmit - KeyBurst.TrailSpeedThreshold) / 260f, 0f, 1f);
            double baseRadius = (1.9 + 1.45 * (((h >> 26) & 0x1F) / 31d) + 0.85 * speedBoost) * (1 - 0.72 * u);
            if (baseRadius < 0.55) continue;
            double radius = baseRadius * size;

            double angle = ((h >> 4) % 360) + (sideSign * (160 + (h % 140))) * dt;
            var (fill, outline) = _fragments.Get(sprite.Tint, opacity);
            var shape = FragmentShapes[(int)((h >> 2) % (uint)FragmentShapes.Length)];

            var m = Matrix.Identity;
            m.Scale(radius, radius);
            m.Rotate(angle);
            m.Translate(px, py);
            var transform = new MatrixTransform(m);
            transform.Freeze();
            dc.PushTransform(transform);
            dc.DrawGeometry(fill, outline, shape);
            dc.Pop();
        }
    }

    private static uint Hash(uint x)
    {
        x ^= x >> 16;
        x *= 0x7feb352du;
        x ^= x >> 15;
        x *= 0x846ca68bu;
        x ^= x >> 16;
        return x;
    }

    // Like the finder stars, render each live glyph once at high resolution.
    // Fade with brushes instead of creating one opacity layer per particle.
    private sealed class GlyphArt
    {
        private readonly RenderTargetBitmap _image = new(78, 78, 288, 288, PixelFormats.Pbgra32);
        private readonly ImageBrush?[] _brushes = new ImageBrush?[24];

        internal GlyphArt(KeyBurst.Sprite sprite, Color accent)
        {
            var i = sprite.Code - KeyBurst.FirstSymbol;
            var label = (uint)i < KeyBurst.Symbols.Length ? KeyBurst.Symbols[i].ToString() : sprite.Code switch
            {
                0x0d => "↵", 0x20 => "␣", 0x09 => "⇥", 0x10 => "⇧", 0x11 => "⌃",
                0x1b => "Esc", 0x12 => "Alt", _ => new KeycapFrame(sprite.Code).Label
            };
            var fill = sprite.Tint switch
            {
                0 => Color.FromRgb(255, 218, 102),
                1 => Color.FromRgb(255, 251, 228),
                _ => Color.FromRgb(accent.R, accent.G, accent.B)
            };
            var brush = new SolidColorBrush(fill);
            var ink = new SolidColorBrush(Color.FromRgb(44, 39, 58));
            var text = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                Face, 19, brush, 1);
            var outline = text.BuildGeometry(default);
            var bounds = outline.Bounds;
            if (bounds.IsEmpty) return;
            var factor = Math.Min(1.15, 18.5 / Math.Max(bounds.Width, bounds.Height));
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform(13, 13));
                dc.PushTransform(new ScaleTransform(factor, factor));
                dc.PushTransform(new TranslateTransform(-bounds.Left - bounds.Width / 2,
                    -bounds.Top - bounds.Height / 2));
                dc.DrawGeometry(null, new Pen(System.Windows.Media.Brushes.White, 4 / factor)
                    { LineJoin = PenLineJoin.Round }, outline);
                dc.DrawGeometry(null, new Pen(ink, 2.6 / factor) { LineJoin = PenLineJoin.Round }, outline);
                dc.DrawGeometry(brush, null, outline);
                dc.Pop();
                dc.Pop();
                dc.Pop();
            }
            _image.Render(visual);
            _image.Freeze();
        }

        public ImageBrush Brush(int alpha)
        {
            if (_brushes[alpha] is { } cached) return cached;
            var brush = new ImageBrush(_image) { Opacity = alpha / 23d };
            brush.Freeze();
            return _brushes[alpha] = brush;
        }
    }

    private static (DrawingGroup, double) Build(KeycapFrame key, Color accent)
    {
        var label = key.Label;
        var ink = new SolidColorBrush(Color.FromRgb(29, 34, 41));
        var outline = new Pen(ink, 1.3);
        var color = Color.FromRgb(accent.R, accent.G, accent.B);
        static byte Tint(byte channel) => (byte)(228 + channel * 27 / 255);
        var top = new SolidColorBrush(Color.FromRgb(Tint(color.R), Tint(color.G), Tint(color.B)));
        var text = label.Length == 0 ? null : new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            Face, label.Length == 1 ? 14 : 11.5, ink, 1);
        var width = text == null ? 23 : Math.Clamp(Math.Ceiling(text.Width + 12), 23, 52);
        var art = new DrawingGroup();
        using (var dc = art.Open())
        {
            var shell = new Rect(-width / 2, -11, width, 23);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(84, 14, 19, 26)), null,
                new Rect(shell.X - .7, -9, width + 1.4, 23), 6, 6);
            dc.DrawRoundedRectangle(new SolidColorBrush(color), outline, shell, 5.5, 5.5);
            dc.DrawRoundedRectangle(top, outline, new Rect(shell.X, -11, width, 19.5), 5, 5);
            if (text != null) dc.DrawText(text, new Point(-text.Width / 2, -1.5 - text.Height / 2));
        }
        art.Freeze();
        return (art, width);
    }
}

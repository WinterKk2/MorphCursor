using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using MorphCursor.App.Interop;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

internal sealed class SystemCursorModeService : IDisposable
{
    private static readonly int[] SystemCursorIds =
    [
        NativeMethods.IdcArrow,
        NativeMethods.IdcIBeam,
        NativeMethods.IdcWait,
        NativeMethods.IdcCross,
        NativeMethods.IdcUpArrow,
        NativeMethods.IdcSizeNwSe,
        NativeMethods.IdcSizeNeSw,
        NativeMethods.IdcSizeWe,
        NativeMethods.IdcSizeNs,
        NativeMethods.IdcSizeAll,
        NativeMethods.IdcNo,
        NativeMethods.IdcHand,
        NativeMethods.IdcAppStarting
    ];

    private readonly object _sync = new();
    private SystemCursorMode _mode;
    private ThemeKey? _themeKey;
    private bool _disposed;

    public SystemCursorModeService()
    {
        // Recover the Windows cursor scheme if an earlier run ended uncleanly.
        ReloadSystemScheme();
    }

    internal string CurrentMode
    {
        get
        {
            lock (_sync)
            {
                return _mode.ToString();
            }
        }
    }

    public void ApplyHidden()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode == SystemCursorMode.Hidden)
            {
                return;
            }

            try
            {
                foreach (var cursorId in SystemCursorIds)
                {
                    Install(cursorId, CreateTransparentCursor());
                }

                _mode = SystemCursorMode.Hidden;
                _themeKey = null;
            }
            catch
            {
                ReloadSystemScheme();
                _mode = SystemCursorMode.Original;
                throw;
            }
        }
    }

    public void ApplyShellTheme(
        CursorSettings settings,
        uint targetDpi = 0)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var systemDpi = targetDpi == 0
                ? NativeMethods.GetDpiForSystem()
                : targetDpi;
            var key = new ThemeKey(
                settings.Preset,
                settings.BaseStyle,
                settings.LinkStyle,
                settings.AccentColor,
                settings.StrokeWidth,
                settings.CursorSize,
                systemDpi);
            if (_mode == SystemCursorMode.ShellTheme &&
                _themeKey == key)
            {
                return;
            }

            var accent = ParseColor(settings.AccentColor);
            var canvasSize = SystemCursorScale.ResolveCanvasSize(
                settings.CursorSize,
                systemDpi);

            try
            {
                // Hidden mode replaces every supported Windows cursor ID with
                // a transparent cursor. Restore the complete system scheme
                // before applying the three themed Shell cursors so wait,
                // resize, move, forbidden, and other states cannot remain
                // transparent when the overlay yields to protected surfaces.
                ReloadSystemScheme();
                Install(
                    NativeMethods.IdcArrow,
                    CreateThemeCursor(
                        accent,
                        canvasSize,
                        hotspotX: settings.BaseStyle == CursorBaseStyle.Dot ? 16 : 1,
                        hotspotY: settings.BaseStyle == CursorBaseStyle.Dot ? 16 : 1,
                        (graphics, color) =>
                            DrawBase(
                                graphics,
                                color,
                                settings.BaseStyle,
                                settings.StrokeWidth)));
                Install(
                    NativeMethods.IdcHand,
                    CreateThemeCursor(
                        accent,
                        canvasSize,
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawCircle(
                            graphics,
                            color,
                            settings.StrokeWidth)));
                Install(
                    NativeMethods.IdcIBeam,
                    CreateThemeCursor(
                        accent,
                        canvasSize,
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawIBeam(
                            graphics,
                            color,
                            settings.StrokeWidth)));

                _mode = SystemCursorMode.ShellTheme;
                _themeKey = key;
            }
            catch
            {
                ReloadSystemScheme();
                _mode = SystemCursorMode.Original;
                _themeKey = null;
                throw;
            }
        }
    }

    public void Restore()
    {
        lock (_sync)
        {
            if (_mode == SystemCursorMode.Original)
            {
                return;
            }

            ReloadSystemScheme();
            _mode = SystemCursorMode.Original;
            _themeKey = null;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            if (_mode != SystemCursorMode.Original)
            {
                ReloadSystemScheme();
                _mode = SystemCursorMode.Original;
            }

            _disposed = true;
        }
    }

    private static nint CreateTransparentCursor()
    {
        const int size = 32;
        var planeBytes = size * size / 8;
        var andPlane = new byte[planeBytes];
        Array.Fill(andPlane, (byte)0xFF);
        var xorPlane = new byte[planeBytes];
        var cursor = NativeMethods.CreateCursor(
            nint.Zero,
            0,
            0,
            size,
            size,
            andPlane,
            xorPlane);
        if (cursor == nint.Zero)
        {
            throw new Win32Exception(
                "Unable to create a transparent system cursor.");
        }

        return cursor;
    }

    private static nint CreateThemeCursor(
        Color accent,
        int canvasSize,
        double hotspotX,
        double hotspotY,
        Action<Graphics, Color> draw)
    {
        using var bitmap = new Bitmap(
            canvasSize,
            canvasSize,
            PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Transparent);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var scale = canvasSize / 32f;
            graphics.ScaleTransform(scale, scale);
            draw(graphics, accent);
        }

        var icon = bitmap.GetHicon();
        try
        {
            if (!NativeMethods.GetIconInfo(icon, out var iconInfo))
            {
                throw new Win32Exception();
            }

            try
            {
                iconInfo.IsIcon = false;
                var hotspotScale = canvasSize / 32d;
                iconInfo.HotspotX = (uint)Math.Clamp(
                    (int)Math.Round(hotspotX * hotspotScale),
                    0,
                    canvasSize - 1);
                iconInfo.HotspotY = (uint)Math.Clamp(
                    (int)Math.Round(hotspotY * hotspotScale),
                    0,
                    canvasSize - 1);
                var cursor = NativeMethods.CreateIconIndirect(ref iconInfo);
                if (cursor == nint.Zero)
                {
                    throw new Win32Exception();
                }

                return cursor;
            }
            finally
            {
                if (iconInfo.ColorBitmap != nint.Zero)
                {
                    NativeMethods.DeleteObject(iconInfo.ColorBitmap);
                }

                if (iconInfo.MaskBitmap != nint.Zero)
                {
                    NativeMethods.DeleteObject(iconInfo.MaskBitmap);
                }
            }
        }
        finally
        {
            NativeMethods.DestroyIcon(icon);
        }
    }

    private static void Install(int cursorId, nint cursor)
    {
        if (NativeMethods.SetSystemCursor(cursor, (uint)cursorId))
        {
            return;
        }

        var error = new Win32Exception();
        NativeMethods.DestroyCursor(cursor);
        throw error;
    }

    private static void DrawBase(
        Graphics graphics,
        Color accent,
        CursorBaseStyle style,
        double strokeWidth)
    {
        switch (style)
        {
            case CursorBaseStyle.Dot:
                using (var outline = new Pen(
                           Color.FromArgb(225, 10, 15, 20),
                           (float)strokeWidth + 2.2f))
                using (var fill = new SolidBrush(accent))
                {
                    graphics.FillEllipse(fill, 12, 12, 8, 8);
                    graphics.DrawEllipse(outline, 12, 12, 8, 8);
                }
                break;
            case CursorBaseStyle.Chevron:
                using (var outline = CreateRoundedPen(
                           Color.FromArgb(225, 10, 15, 20),
                           (float)strokeWidth + 2.8f))
                using (var line = CreateRoundedPen(
                           accent,
                           (float)strokeWidth))
                {
                    var points = new[]
                    {
                        new PointF(7, 17),
                        new PointF(2, 2),
                        new PointF(15, 11)
                    };
                    graphics.DrawLines(outline, points);
                    graphics.DrawLines(line, points);
                }
                break;
            case CursorBaseStyle.WindowsArrow:
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(
                    [
                        new PointF(1, 1),
                        new PointF(1, 22),
                        new PointF(6, 17),
                        new PointF(9, 24),
                        new PointF(13, 22),
                        new PointF(10, 15),
                        new PointF(19, 15)
                    ]);
                    FillOutlined(
                        graphics,
                        path,
                        accent,
                        (float)strokeWidth);
                }
                break;
            default:
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(
                    [
                        new PointF(2, 2),
                        new PointF(6, 19),
                        new PointF(10, 12),
                        new PointF(18, 11)
                    ]);
                    FillOutlined(
                        graphics,
                        path,
                        accent,
                        (float)strokeWidth);
                }
                break;
        }
    }

    private static void DrawCircle(
        Graphics graphics,
        Color accent,
        double strokeWidth)
    {
        using var outline = CreateRoundedPen(
            Color.FromArgb(225, 10, 15, 20),
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            accent,
            (float)strokeWidth);
        graphics.DrawEllipse(outline, 8, 8, 16, 16);
        graphics.DrawEllipse(accentPen, 8, 8, 16, 16);
    }

    private static void DrawIBeam(
        Graphics graphics,
        Color accent,
        double strokeWidth)
    {
        using var outline = CreateRoundedPen(
            Color.FromArgb(225, 10, 15, 20),
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            accent,
            (float)strokeWidth);
        foreach (var pen in new[] { outline, accentPen })
        {
            graphics.DrawLine(pen, 16, 6, 16, 26);
        }
    }

    private static void FillOutlined(
        Graphics graphics,
        GraphicsPath path,
        Color accent,
        float strokeWidth)
    {
        using var outline = new Pen(
            Color.FromArgb(225, 10, 15, 20),
            strokeWidth + 1.8f)
        {
            LineJoin = LineJoin.Round
        };
        using var fill = new SolidBrush(accent);
        graphics.DrawPath(outline, path);
        graphics.FillPath(fill, path);
    }

    private static Pen CreateRoundedPen(Color color, float width) =>
        new(color, width)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

    private static Color ParseColor(string value)
    {
        if (value.Length == 9 && value[0] == '#')
        {
            return Color.FromArgb(
                Convert.ToByte(value.Substring(1, 2), 16),
                Convert.ToByte(value.Substring(3, 2), 16),
                Convert.ToByte(value.Substring(5, 2), 16),
                Convert.ToByte(value.Substring(7, 2), 16));
        }

        return ColorTranslator.FromHtml(value);
    }

    private static void ReloadSystemScheme()
    {
        if (!NativeMethods.SystemParametersInfo(
                NativeMethods.SpiSetCursors,
                0,
                nint.Zero,
                0))
        {
            throw new Win32Exception(
                "Unable to restore the Windows cursor scheme.");
        }
    }

    private readonly record struct ThemeKey(
        CursorPreset Preset,
        CursorBaseStyle BaseStyle,
        LinkCursorStyle LinkStyle,
        string AccentColor,
        double StrokeWidth,
        double CursorSize,
        uint SystemDpi);

    private enum SystemCursorMode
    {
        Original,
        Hidden,
        ShellTheme
    }
}

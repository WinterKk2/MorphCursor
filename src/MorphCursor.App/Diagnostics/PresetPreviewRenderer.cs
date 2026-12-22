using System.Numerics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.App.Rendering;
using MorphCursor.Core;
using Color = System.Windows.Media.Color;
using FlowDirection = System.Windows.FlowDirection;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace MorphCursor.App.Diagnostics;

internal static class PresetPreviewRenderer
{
    private const int Width = 1280;
    private const int Height = 1120;

    internal static void Save(string outputPath)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(
                new SolidColorBrush(Color.FromRgb(12, 15, 19)),
                null,
                new Rect(0, 0, Width, Height));

            var presets = Enum.GetValues<CursorPreset>();
            for (var index = 0; index < presets.Length; index++)
            {
                DrawPreset(
                    context,
                    presets[index],
                    index * 320);
            }
        }

        var bitmap = new RenderTargetBitmap(
            Width,
            Height,
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(outputPath);
        encoder.Save(stream);
    }

    private static void DrawPreset(
        DrawingContext context,
        CursorPreset preset,
        double left)
    {
        var settings = PresetCatalog.Create(preset) with
        {
            ShowDiagnostics = false,
            ShellCursorFallback = false,
            HideNativeCursor = false
        };
        var panel = new Rect(left + 12, 12, 296, 1096);
        context.DrawRoundedRectangle(
            new SolidColorBrush(Color.FromRgb(26, 31, 38)),
            new Pen(
                new SolidColorBrush(Color.FromRgb(49, 58, 68)),
                1),
            panel,
            16,
            16);
        context.DrawRoundedRectangle(
            new SolidColorBrush(Color.FromRgb(235, 237, 238)),
            null,
            new Rect(left + 24, 176, 272, 270),
            10,
            10);

        DrawLabel(
            context,
            preset switch
            {
                CursorPreset.NeonTrail => "CUT / 切角箭头",
                CursorPreset.SoftDot => "DOT / 柔和圆点",
                CursorPreset.WindowsClassic =>
                    "WIN / Windows 经典",
                _ => "V / V 形指针"
            },
            new Point(left + 30, 28),
            Color.FromRgb(238, 242, 245),
            16);
        DrawLabel(
            context,
            "常态          左键          右键",
            new Point(left + 45, 70),
            Color.FromRgb(144, 155, 166),
            12);
        DrawLabel(
            context,
            "链接          文本          精确",
            new Point(left + 45, 204),
            Color.FromRgb(86, 94, 102),
            12);

        DrawState(
            settings,
            context,
            new Point(left + 72, 126),
            CursorState.Arrow);
        DrawState(
            settings,
            context,
            new Point(left + 160, 126),
            CursorState.Arrow,
            leftPressed: true);
        DrawState(
            settings,
            context,
            new Point(left + 248, 126),
            CursorState.Arrow,
            rightPressed: true);
        DrawState(
            settings,
            context,
            new Point(left + 72, 270),
            CursorState.Link);
        DrawState(
            settings,
            context,
            new Point(left + 160, 270),
            CursorState.Text);
        DrawState(
            settings,
            context,
            new Point(left + 248, 270),
            CursorState.Crosshair);

        DrawLabel(
            context,
            "忙 / 旋转线             后台工作 / 指针＋线",
            new Point(left + 45, 344),
            Color.FromRgb(86, 94, 102),
            11);
        DrawState(
            settings,
            context,
            new Point(left + 92, 398),
            CursorState.Wait);
        DrawState(
            settings,
            context,
            new Point(left + 224, 398),
            CursorState.AppStarting);

        DrawLabel(
            context,
            "箭头 → 文本 / 连续折叠过渡",
            new Point(left + 30, 478),
            Color.FromRgb(144, 155, 166),
            12);
        var transitionProgresses =
            new[] { 0d, 0.2, 0.4, 0.6, 0.8, 1d };
        for (var index = 0;
             index < transitionProgresses.Length;
             index++)
        {
            DrawTransitionFrame(
                settings,
                context,
                new Point(left + 46 + index * 46, 566),
                transitionProgresses[index],
                CursorState.Text);
        }

        DrawLabel(
            context,
            settings.BaseStyle switch
            {
                CursorBaseStyle.Dot =>
                    "普通 → 链接 / 外扩成圆，填充向内收回",
                CursorBaseStyle.Chevron =>
                    "普通 → 链接 / V 变圆弧，再闭合成圆",
                _ =>
                    "普通 → 链接 / 边缘膨胀，填充向内收回"
            },
            new Point(left + 30, 620),
            Color.FromRgb(144, 155, 166),
            12);
        for (var index = 0;
             index < transitionProgresses.Length;
             index++)
        {
            DrawTransitionFrame(
                settings,
                context,
                new Point(left + 46 + index * 46, 700),
                transitionProgresses[index],
                CursorState.Link);
        }

        DrawLabel(
            context,
            "二维惯性 / 热点固定，方向随移动向量变化",
            new Point(left + 30, 754),
            Color.FromRgb(144, 155, 166),
            12);
        var inertiaDirections = new[]
        {
            new Vector2(1_800, 0),
            new Vector2(1_300, 1_300),
            new Vector2(0, 1_800),
            new Vector2(-1_300, 1_300),
            new Vector2(-1_800, 0),
            new Vector2(0, -1_800)
        };
        for (var index = 0; index < inertiaDirections.Length; index++)
        {
            DrawInertiaFrame(
                settings,
                context,
                new Point(left + 46 + index * 46, 832),
                inertiaDirections[index]);
        }

        DrawLabel(
            context,
            "禁止(整体)   手型(常态/点击)   →手型过渡",
            new Point(left + 30, 888),
            Color.FromRgb(144, 155, 166),
            12);
        DrawState(
            settings,
            context,
            new Point(left + 54, 960),
            CursorState.Forbidden);
        var handSettings = settings with { LinkStyle = LinkCursorStyle.Hand };
        DrawState(
            handSettings,
            context,
            new Point(left + 118, 954),
            CursorState.Link);
        DrawState(
            handSettings,
            context,
            new Point(left + 178, 954),
            CursorState.Link,
            leftPressed: true);
        DrawTransitionFrame(
            handSettings,
            context,
            new Point(left + 232, 954),
            0.45,
            CursorState.Link);
        DrawTransitionFrame(
            handSettings,
            context,
            new Point(left + 276, 954),
            0.8,
            CursorState.Link);
    }

    private static void DrawInertiaFrame(
        CursorSettings settings,
        DrawingContext context,
        Point position,
        Vector2 movementVelocity)
    {
        var surface = new CursorSurface();
        surface.Configure(settings);
        surface.Measure(new Size(Width, Height));
        surface.Arrange(new Rect(0, 0, Width, Height));

        surface.UpdateCursor(
            position,
            CursorState.Arrow,
            false,
            false,
            1d / 144,
            Vector2.Zero,
            144,
            0);
        for (var step = 0; step < 16; step++)
        {
            surface.UpdateCursor(
                position,
                CursorState.Arrow,
                false,
                false,
                1d / 144,
                movementVelocity,
                144,
                0);
        }

        surface.RenderForBenchmark(context);
    }

    private static void DrawState(
        CursorSettings settings,
        DrawingContext context,
        Point position,
        CursorState state,
        bool leftPressed = false,
        bool rightPressed = false)
    {
        var surface = new CursorSurface();
        surface.Configure(settings);
        surface.Measure(new Size(Width, Height));
        surface.Arrange(new Rect(0, 0, Width, Height));

        for (var step = 0; step < 16; step++)
        {
            surface.UpdateCursor(
                position,
                state,
                leftPressed,
                rightPressed,
                deltaSeconds: 1d / 144,
                Vector2.Zero,
                framesPerSecond: 144,
                updateMilliseconds: 0);
        }

        surface.RenderForBenchmark(context);
    }

    private static void DrawTransitionFrame(
        CursorSettings settings,
        DrawingContext context,
        Point position,
        double transitionProgress,
        CursorState targetState)
    {
        var surface = new CursorSurface();
        surface.Configure(settings);
        surface.Measure(new Size(Width, Height));
        surface.Arrange(new Rect(0, 0, Width, Height));

        for (var step = 0; step < 12; step++)
        {
            surface.UpdateCursor(
                position,
                CursorState.Arrow,
                false,
                false,
                1d / 144,
                Vector2.Zero,
                144,
                0);
        }

        surface.UpdateCursor(
            position,
            targetState,
            false,
            false,
            1d / 144,
            Vector2.Zero,
            144,
            0);
        var transitionSteps = (int)Math.Round(
            transitionProgress
            * 144
            / settings.TransitionSpeed);
        for (var step = 0; step < transitionSteps; step++)
        {
            surface.UpdateCursor(
                position,
                targetState,
                false,
                false,
                1d / 144,
                Vector2.Zero,
                144,
                0);
        }

        surface.RenderForBenchmark(context);
    }

    private static void DrawLabel(
        DrawingContext context,
        string text,
        Point origin,
        Color color,
        double size)
    {
        var formatted = new FormattedText(
            text,
            System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            size,
            new SolidColorBrush(color),
            1);
        context.DrawText(formatted, origin);
    }
}

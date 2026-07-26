using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.App.Rendering;
using MorphCursor.Core;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace MorphCursor.App.Diagnostics;

internal static class HeadlessRenderBenchmark
{
    internal static BenchmarkReport Run(int frameCount = 600)
    {
        var results = new List<PresetBenchmark>();

        foreach (var preset in Enum.GetValues<CursorPreset>())
        {
            var settings = PresetCatalog.Create(preset) with
            {
                ShowDiagnostics = false,
                ShellCursorFallback = false
            };
            var surface = new CursorSurface();
            surface.Configure(settings);
            surface.Measure(new Size(400, 300));
            surface.Arrange(new Rect(0, 0, 400, 300));

            var target = new RenderTargetBitmap(
                400,
                300,
                96,
                96,
                PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            var stopwatch = Stopwatch.StartNew();
            var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();

            for (var frame = 0; frame < frameCount; frame++)
            {
                var angle = frame * 0.055;
                var position = new Point(
                    200 + Math.Cos(angle) * 110,
                    150 + Math.Sin(angle * 1.37) * 85);
                var velocity = new Vector2(
                    (float)(-Math.Sin(angle) * 1_500),
                    (float)(Math.Cos(angle * 1.37) * 1_250));
                var state = ((frame / 50) % 6) switch
                {
                    0 => CursorState.Arrow,
                    1 => CursorState.Link,
                    2 => CursorState.Text,
                    3 => CursorState.Crosshair,
                    4 => CursorState.Wait,
                    _ => CursorState.AppStarting
                };

                surface.UpdateCursor(
                    position,
                    state,
                    leftPressed: frame % 120 < 8,
                    rightPressed: frame % 180 is >= 90 and < 98,
                    deltaSeconds: 1d / settings.RefreshRate,
                    velocity,
                    framesPerSecond: settings.RefreshRate,
                    updateMilliseconds: 0);
                using (var drawingContext = visual.RenderOpen())
                {
                    surface.RenderForBenchmark(drawingContext);
                }

                target.Render(visual);
            }

            stopwatch.Stop();
            var allocated =
                GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
            results.Add(new PresetBenchmark(
                preset,
                frameCount,
                stopwatch.Elapsed.TotalMilliseconds / frameCount,
                allocated / (double)frameCount));
        }

        var behaviorSettings = PresetCatalog.Create(CursorPreset.VibeMinimal) with
        {
            ShellCursorFallback = false
        };
        var behaviorSurface = new CursorSurface();
        behaviorSurface.Configure(behaviorSettings);
        behaviorSurface.UpdateCursor(
            new Point(10, 10),
            CursorState.Arrow,
            false,
            false,
            1d / 120,
            Vector2.Zero,
            120,
            0);
        behaviorSurface.UpdateCursor(
            new Point(40, 10),
            CursorState.Arrow,
            false,
            false,
            1d / 120,
            new Vector2(1_000, 0),
            120,
            0);

        behaviorSurface.UpdateCursor(
            new Point(40, 10),
            CursorState.Arrow,
            true,
            false,
            1d / 120,
            Vector2.Zero,
            120,
            0);
        var leftResponse = behaviorSurface.LeftPressAmount;
        behaviorSurface.UpdateCursor(
            new Point(40, 10),
            CursorState.Arrow,
            false,
            true,
            1d / 120,
            Vector2.Zero,
            120,
            0);
        var rightResponse = behaviorSurface.RightPressAmount;
        var distinctButtonResponses =
            leftResponse > 0.05 && rightResponse > 0.05;

        return new BenchmarkReport(
            results,
            results.Max(result => result.AverageMillisecondsPerFrame),
            MaximumRecommendedMillisecondsPerFrame: 4,
            distinctButtonResponses);
    }
}

internal sealed record BenchmarkReport(
    IReadOnlyList<PresetBenchmark> Presets,
    double SlowestAverageMillisecondsPerFrame,
    double MaximumRecommendedMillisecondsPerFrame,
    bool DistinctButtonResponses)
{
    internal bool Passed =>
        SlowestAverageMillisecondsPerFrame
        <= MaximumRecommendedMillisecondsPerFrame
        && DistinctButtonResponses;
}

internal sealed record PresetBenchmark(
    CursorPreset Preset,
    int Frames,
    double AverageMillisecondsPerFrame,
    double AllocatedBytesPerFrame);

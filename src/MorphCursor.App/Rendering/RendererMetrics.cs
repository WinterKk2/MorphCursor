namespace MorphCursor.App.Rendering;

internal sealed record RendererMetrics(
    string Renderer,
    long RenderedFrames,
    double ElapsedSeconds,
    double EffectiveFramesPerSecond,
    double AverageUpdateMilliseconds,
    int ConfiguredRefreshRate);


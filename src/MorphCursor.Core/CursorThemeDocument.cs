namespace MorphCursor.Core;

public sealed record CursorThemeDocument
{
    public int SchemaVersion { get; init; } = 1;

    public string Name { get; init; } = "MorphCursor Theme";

    public CursorSettings Settings { get; init; } =
        PresetCatalog.Create(CursorPreset.VibeMinimal);
}

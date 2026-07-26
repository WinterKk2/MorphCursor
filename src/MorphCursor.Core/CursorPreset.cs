using System.Text.Json.Serialization;

namespace MorphCursor.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CursorPreset
{
    VibeMinimal,
    NeonTrail,
    SoftDot,
    WindowsClassic
}

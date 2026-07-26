using System.Text.Json.Serialization;

namespace MorphCursor.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CursorBaseStyle
{
    AdaptiveArrow,
    WindowsArrow,
    Chevron,
    CutArrow,
    Dot
}

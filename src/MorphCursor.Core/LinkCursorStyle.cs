using System.Text.Json.Serialization;

namespace MorphCursor.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LinkCursorStyle
{
    Circle,
    Hand
}


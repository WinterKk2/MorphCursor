using System.Text.Json.Serialization;

namespace MorphCursor.Core;

// Primary and secondary keep the preset's original left and right motion,
// including their tint and rebound. Any physical button can trigger them.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ButtonAnimation
{
    Primary,
    Squeeze,
    Secondary,
    None
}

using System.Text.Json.Serialization;

namespace MorphCursor.Core;

// An absent size follows the preset's default. Keep an explicit setting even
// when it equals today's default so a later change cannot overwrite it.
public sealed record CursorSizes
{
    public static readonly CursorSizes Empty = new();

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Arrow { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Link { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Text { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Crosshair { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Wait { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? AppStarting { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Forbidden { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Move { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ResizeHorizontal { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ResizeVertical { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ResizeDiagonalDown { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? ResizeDiagonalUp { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? UpArrow { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Help { get; init; }

    public double? this[CursorState state] => state switch
    {
        CursorState.Arrow => Arrow,
        CursorState.Link => Link,
        CursorState.Text => Text,
        CursorState.Crosshair => Crosshair,
        CursorState.Wait => Wait,
        CursorState.AppStarting => AppStarting,
        CursorState.Forbidden => Forbidden,
        CursorState.Move => Move,
        CursorState.ResizeHorizontal => ResizeHorizontal,
        CursorState.ResizeVertical => ResizeVertical,
        CursorState.ResizeDiagonalDown => ResizeDiagonalDown,
        CursorState.ResizeDiagonalUp => ResizeDiagonalUp,
        CursorState.UpArrow => UpArrow,
        CursorState.Help => Help,
        _ => null
    };

    public CursorSizes Set(CursorState state, double? size)
    {
        size = Valid(size);
        if (this[state] == size) return this;
        return state switch
        {
            CursorState.Arrow => this with { Arrow = size },
            CursorState.Link => this with { Link = size },
            CursorState.Text => this with { Text = size },
            CursorState.Crosshair => this with { Crosshair = size },
            CursorState.Wait => this with { Wait = size },
            CursorState.AppStarting => this with { AppStarting = size },
            CursorState.Forbidden => this with { Forbidden = size },
            CursorState.Move => this with { Move = size },
            CursorState.ResizeHorizontal => this with { ResizeHorizontal = size },
            CursorState.ResizeVertical => this with { ResizeVertical = size },
            CursorState.ResizeDiagonalDown => this with { ResizeDiagonalDown = size },
            CursorState.ResizeDiagonalUp => this with { ResizeDiagonalUp = size },
            CursorState.UpArrow => this with { UpArrow = size },
            CursorState.Help => this with { Help = size },
            _ => this
        };
    }

    internal CursorSizes Normalize()
    {
        if (ReferenceEquals(this, Empty)) return this;
        var sizes = this;
        for (var state = CursorState.Arrow; state <= CursorState.Help; state++)
            sizes = sizes.Set(state, this[state]);
        return sizes == Empty ? Empty : sizes;
    }

    private static double? Valid(double? value) =>
        value is double size && double.IsFinite(size) ? Math.Clamp(size, .5, 3) : null;
}

using System.Globalization;
using System.Text.Json.Serialization;

namespace MorphCursor.Core;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum CursorColorMode
{
    Original,
    Inverted,
    Swapped,
    BlackOnWhite,
    WhiteOnBlack
}

// Keep the editable palette in the preset. Display modes never overwrite it.
public readonly record struct CursorColors(string Fill, string Outline)
{
    public const string DefaultOutline = "#E10A0F14";

    public static bool BothTransparent(string? fill, string? outline) =>
        fill is { Length: 9 } && fill.StartsWith("#00", StringComparison.Ordinal) &&
        outline is { Length: 9 } && outline.StartsWith("#00", StringComparison.Ordinal);

    public static bool IsMonochrome(CursorColorMode mode) =>
        mode is CursorColorMode.BlackOnWhite or CursorColorMode.WhiteOnBlack;

    public static CursorColors Resolve(CursorSettings settings) =>
        new CursorColors(settings.AccentColor, settings.OutlineColor).Transform(settings.ColorMode);

    // Inversion and swapping are their own inverse. Editors can show the
    // actual displayed colors and map edits back into the saved palette.
    public CursorColors Transform(CursorColorMode mode) => mode switch
    {
        CursorColorMode.Inverted => new(Invert(Fill), Invert(Outline)),
        CursorColorMode.Swapped => new(Outline, Fill),
        CursorColorMode.BlackOnWhite => new("#000000", "#FFFFFF"),
        CursorColorMode.WhiteOnBlack => new("#FFFFFF", "#000000"),
        _ => this
    };

    private static string Invert(string value)
    {
        var rgb = int.Parse(value.AsSpan(^6), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return $"{value[..^6]}{rgb ^ 0xFFFFFF:X6}";
    }
}

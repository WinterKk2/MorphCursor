using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace MorphCursor.Core;

public static class CursorThemeCodec
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        TypeInfoResolver = ThemeResolver(),
        WriteIndented = true
    };

    // Themes are portable artwork. Leave the user's local display choice alone.
    private static DefaultJsonTypeInfoResolver ThemeResolver()
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info =>
        {
            if (info.Type != typeof(CursorSettings)) return;
            for (int i = info.Properties.Count - 1; i >= 0; i--)
            {
                if (info.Properties[i].Name.Equals(nameof(CursorSettings.ShowKeyLetters), StringComparison.OrdinalIgnoreCase) ||
                    info.Properties[i].Name.Equals(nameof(CursorSettings.ExcludeFromCapture), StringComparison.OrdinalIgnoreCase) ||
                    info.Properties[i].Name.Equals(nameof(CursorSettings.Language), StringComparison.OrdinalIgnoreCase))
                    info.Properties.RemoveAt(i);
            }
        });
        return resolver;
    }

    public static string Serialize(
        CursorSettings settings,
        string name = "MorphCursor Theme")
    {
        var document = new CursorThemeDocument
        {
            Name = string.IsNullOrWhiteSpace(name)
                ? "MorphCursor Theme"
                : name.Trim(),
            Settings = settings.Normalize()
        };

        return JsonSerializer.Serialize(document, Options);
    }

    public static CursorThemeDocument Deserialize(string json)
    {
        var document = JsonSerializer.Deserialize<CursorThemeDocument>(
            json,
            Options) ?? throw new InvalidDataException(
                "The theme file is empty.");

        if (document.SchemaVersion != 1)
        {
            throw new InvalidDataException(
                $"Unsupported theme schema version: {document.SchemaVersion}.");
        }

        if (document.Settings is null)
        {
            throw new InvalidDataException(
                "The theme file does not contain cursor settings.");
        }

        return document with
        {
            Name = string.IsNullOrWhiteSpace(document.Name)
                ? "Imported Theme"
                : document.Name.Trim(),
            Settings = document.Settings.Normalize()
        };
    }
}

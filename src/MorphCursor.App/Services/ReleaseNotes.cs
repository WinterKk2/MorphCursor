using System.IO;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

internal sealed record ReleaseHighlight(string Title, string Detail);

internal static class ReleaseNotes
{
    // Only the EXE is replaced. Embed the same versioned notes published on GitHub.
    internal static IReadOnlyList<ReleaseHighlight> Read(UiLanguage language = UiLanguage.Chinese)
    {
        using var stream = typeof(ReleaseNotes).Assembly.GetManifestResourceStream("MorphCursor.ReleaseNotes.md");
        if (stream is null) return [];
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), language);
    }

    internal static IReadOnlyList<ReleaseHighlight> Parse(string markdown, UiLanguage language = UiLanguage.Chinese)
    {
        var items = new List<ReleaseHighlight>();
        bool inSection = false;
        var heading = language == UiLanguage.English ? "### English" : "### 本版更新";
        using var reader = new StringReader(markdown);
        while (reader.ReadLine() is { } line)
        {
            if (!inSection)
            {
                inSection = line.Trim() == heading;
                continue;
            }
            if (line.StartsWith('#')) break;
            if (!line.StartsWith("- **", StringComparison.Ordinal)) continue;
            var end = line.IndexOf("**", 4, StringComparison.Ordinal);
            if (end <= 4) continue;
            var detail = line[(end + 2)..].Trim();
            if (detail.Length > 0) items.Add(new(line[4..end].Trim(), detail));
        }
        return items;
    }
}

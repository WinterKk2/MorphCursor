namespace MorphCursor.Core;

public sealed class CursorExclusions
{
    private readonly HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);

    public CursorExclusions(string? list)
    {
        foreach (var entry in (list ?? "").Split([',', '，', '、', ';', '；', '\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var name = StripExtension(entry);
            if (name.Length > 0 && name.IndexOfAny(['\\', '/', ':', '*', '?']) < 0)
                _names.Add(name);
        }
    }

    public bool Enabled => _names.Count != 0;
    public bool Matches(string processName) => _names.Contains(StripExtension(processName));
    private static string StripExtension(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
}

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

    public const string LosslessOutput = "LosslessScaling";
    public const string MagpieOutput = "Window_Magpie_967EB565-6F73-4E94-AE53-00CC42592A22";

    // Match the actual output, never the configuration UI or a black backdrop.
    public static bool IsScalingSurface(string processName, string windowClass) => windowClass switch
    {
        LosslessOutput => StripExtension(processName).Equals("LosslessScaling", StringComparison.OrdinalIgnoreCase),
        MagpieOutput => StripExtension(processName).StartsWith("Magpie", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    public bool Enabled => _names.Count != 0;
    public bool Matches(string processName) => _names.Contains(StripExtension(processName));
    private static string StripExtension(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
}

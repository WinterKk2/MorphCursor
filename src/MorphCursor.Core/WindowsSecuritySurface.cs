namespace MorphCursor.Core;

public static class WindowsSecuritySurface
{
    // Display policy only. Match a dedicated Windows Security or SmartScreen
    // UI owner under the pointer, including either side of a hosted window.
    // Dialog, XAML and toast classes are shared by unrelated applications.
    public static bool IsStaticOnly(string processName, string windowClass,
        string rootWindowClass, string? rootProcessName = null) =>
        IsSecurityUi(processName) || IsSecurityUi(rootProcessName);

    private static bool IsSecurityUi(string? processName)
    {
        if (string.IsNullOrEmpty(processName)) return false;
        var name = processName.AsSpan();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return name.Equals("SecHealthUI", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("SecurityHealthHost", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("SecurityHealthSystray", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("CHXSmartScreen", StringComparison.OrdinalIgnoreCase) ||
            name.Equals("SmartScreen", StringComparison.OrdinalIgnoreCase);
    }
}

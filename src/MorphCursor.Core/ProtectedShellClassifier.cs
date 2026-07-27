namespace MorphCursor.Core;

public static class ProtectedShellClassifier
{
    private static readonly HashSet<string> TaskbarRootClasses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd"
        };

    private static readonly HashSet<string> TaskbarPreviewClasses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "TaskListThumbnailWnd",
            "XamlExplorerHostIslandWindow",
            "Windows.UI.Composition.DesktopWindowContentBridge"
        };

    private static readonly HashSet<string> ShellProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "explorer",
            "ShellExperienceHost",
            "ShellHost"
        };

    private static readonly HashSet<string> ShellFlyoutProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "ShellExperienceHost",
            "ShellHost"
        };

    private static readonly HashSet<string> OpenWithProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "OpenWith",
            "OpenWithHost"
        };

    public static bool IsProtectedSurface(
        string processName,
        string windowClass,
        string rootWindowClass)
    {
        if (OpenWithProcessNames.Contains(processName))
        {
            return true;
        }

        var shellHostedOpenWith =
            ShellProcessNames.Contains(processName)
            && (windowClass.Contains(
                    "OpenWith",
                    StringComparison.OrdinalIgnoreCase)
                || rootWindowClass.Contains(
                    "OpenWith",
                    StringComparison.OrdinalIgnoreCase));
        return shellHostedOpenWith ||
               IsTaskbarSurface(
                   processName,
                   windowClass,
                   rootWindowClass);
    }

    public static bool IsTaskbarSurface(
        string processName,
        string windowClass,
        string rootWindowClass)
    {
        if (TaskbarRootClasses.Contains(rootWindowClass))
        {
            return true;
        }

        if (ShellFlyoutProcessNames.Contains(processName))
        {
            return true;
        }

        if (!ShellProcessNames.Contains(processName))
        {
            return false;
        }

        return TaskbarPreviewClasses.Contains(windowClass) ||
               TaskbarPreviewClasses.Contains(rootWindowClass) ||
               windowClass.Contains(
                   "TaskList",
                   StringComparison.OrdinalIgnoreCase) ||
               rootWindowClass.Contains(
                   "TaskList",
                   StringComparison.OrdinalIgnoreCase);
    }
}

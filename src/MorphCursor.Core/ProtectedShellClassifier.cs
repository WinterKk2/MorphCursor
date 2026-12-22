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
            "MultitaskingViewFrame",
            "TaskSwitcherWnd",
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

    private const string WindowsSearchHost = "SearchHost";
    private static readonly HashSet<string> ShellFlyoutProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "ShellExperienceHost",
            "ShellHost",
            WindowsSearchHost
        };

    private static readonly HashSet<string> OpenWithProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "OpenWith",
            "OpenWithHost",
            "Taskmgr"
        };

    public static bool IsStartHost(string? processName) =>
        string.Equals(processName, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase);

    public static bool IsExplorerPopup(
        string processName,
        string windowClass,
        string rootWindowClass,
        string? rootProcessName = null) =>
        IsExplorerMenuWindow(processName, windowClass, "#32768") ||
        IsExplorerMenuWindow(rootProcessName ?? processName, rootWindowClass, "#32768") ||
        IsExplorerXamlPopup(processName, windowClass, rootWindowClass, rootProcessName);

    private static bool IsExplorerXamlPopup(
        string processName, string windowClass, string rootWindowClass, string? rootProcessName) =>
        IsExplorerMenuWindow(processName, windowClass, "Xaml_WindowedPopupClass") ||
        IsExplorerMenuWindow(rootProcessName ?? processName, rootWindowClass, "Xaml_WindowedPopupClass");

    private static bool IsExplorerMenuWindow(string processName, string windowClass, string menuClass) =>
        windowClass == menuClass &&
        processName.Equals("explorer", StringComparison.OrdinalIgnoreCase);

    public static bool IsProtectedSurface(
        string processName,
        string windowClass,
        string rootWindowClass,
        bool startMenuVisible = false,
        string? rootProcessName = null,
        bool popupOutsideDesktop = false)
    {
        // A cross-process child inherits its Start or Search host's fallback.
        if (IsStartHost(processName) || IsStartHost(rootProcessName) ||
            OpenWithProcessNames.Contains(processName) ||
            string.Equals(rootProcessName, WindowsSearchHost, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var stackedStartPopupMenu =
            (startMenuVisible &&
             IsExplorerPopup(processName, windowClass, rootWindowClass, rootProcessName)) ||
            (popupOutsideDesktop &&
             IsExplorerXamlPopup(processName, windowClass, rootWindowClass, rootProcessName));
        var shellHostedOpenWith =
            ShellProcessNames.Contains(processName)
            && (windowClass.Contains(
                    "OpenWith",
                    StringComparison.OrdinalIgnoreCase)
                || rootWindowClass.Contains(
                    "OpenWith",
                    StringComparison.OrdinalIgnoreCase));
        return stackedStartPopupMenu ||
               shellHostedOpenWith ||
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

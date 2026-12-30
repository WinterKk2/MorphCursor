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
            ExplorerIsland,
            "Windows.UI.Composition.DesktopWindowContentBridge"
        };

    private static readonly HashSet<string> ShellProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "explorer",
            "ShellExperienceHost",
            "ShellHost"
        };

    private static readonly HashSet<string> SearchHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "SearchHost", "SearchApp", "SearchUI"
    };

    // Only an actual hit (including a hosted widget) or an interactive
    // foreground window counts. Game Bar's background services stay alive.
    public static bool IsGameBar(string? processName) =>
        string.Equals(processName, "GameBar", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(processName, "XboxGameBar", StringComparison.OrdinalIgnoreCase);

    // Explorer also uses this class for small flyouts. Only a monitor-sized
    // island should protect the whole desktop during task switching.
    public const string ExplorerIsland = "XamlExplorerHostIslandWindow";

    public static bool IsTaskViewHost(string windowClass) =>
        windowClass is ExplorerIsland or "Windows.UI.Composition.DesktopWindowContentBridge" or
            "Windows.UI.Core.CoreWindow";

    public static bool IsTaskView(string? processName, string windowClass, bool coversMonitor) =>
        windowClass == "MultitaskingViewFrame" ||
        (coversMonitor && IsTaskViewHost(windowClass) && processName != null &&
            ShellProcessNames.Contains(processName));

    public static bool IsSystemOverlay(string? processName, string windowClass, bool coversMonitor = false) =>
        IsGameBar(processName) || windowClass == "TaskSwitcherWnd" ||
        IsTaskView(processName, windowClass, coversMonitor);

    private static bool IsSearchHost(string? processName) =>
        processName is not null && SearchHosts.Contains(processName);

    private static readonly HashSet<string> ShellFlyoutProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "ShellExperienceHost",
            "ShellHost"
        };

    private static readonly HashSet<string> TextInputHosts =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "TextInputHost",
            "WindowsInternal.ComposableShell.Experiences.TextInput.InputApp",
            "ChsIME",
            "ChtIME"
        };

    // TSF can create these windows in the editor process itself. Match the
    // candidate classes, never the foreground editor or a generic IME helper.
    private static readonly HashSet<string> CandidateClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft.IME.CandidateWindow.View", "Microsoft.IME.UIManager.CandidateWindow.Host",
        "SoPy_Comp", "SoPy_Comp2", "SoPy_Cand"
    };

    private static bool IsInputWindow(string process, string name)
    {
        if (TextInputHosts.Contains(process) || CandidateClasses.Contains(name) ||
            name.StartsWith("MSCandUI", StringComparison.OrdinalIgnoreCase))
            return true;
        // Weasel's configuration preview reuses the actual candidate class.
        if (name == "WeaselPanel")
            return !process.Equals("WeaselDeployer", StringComparison.OrdinalIgnoreCase);
        // InputSwitch.dll also creates a dismissal overlay. Only the flyout
        // itself should change cursor routing during Win+Space.
        if (name == "Shell_InputSwitchTopLevelWindow")
            return process.Length == 0 || ShellProcessNames.Contains(process) ||
                   process.Equals("InputSwitch", StringComparison.OrdinalIgnoreCase) ||
                   process.Equals("ctfmon", StringComparison.OrdinalIgnoreCase);
        return (name is "CiceroUIWndFrame" or "#32768") &&
               process.Equals("ctfmon", StringComparison.OrdinalIgnoreCase);
    }

    // Gate style queries on the root owner. A hosted child may have a different PID.
    public static bool MayHaveInputPopup(string? processName) =>
        string.Equals(processName, "ctfmon", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(processName, "wetype_renderer", StringComparison.OrdinalIgnoreCase);

    // inputPopup means WS_POPUP with WS_EX_NOACTIVATE or WS_EX_TOPMOST.
    private static bool IsInputPopup(string process, string name)
    {
        if (process.Equals("ctfmon", StringComparison.OrdinalIgnoreCase))
            return name is "CandidateWindowClass" or "Xaml_WindowedPopupClass" or
                "Windows.UI.Core.CoreWindow" or ExplorerIsland;

        // WeType draws in its own renderer. Exclude normal dialogs and the
        // invisible helper classes created for ordinary text input.
        return process.Equals("wetype_renderer", StringComparison.OrdinalIgnoreCase) &&
               name is not ("" or "#32770" or "IME" or "MSCTFIME UI" or "Edit");
    }

    private static readonly HashSet<string> OpenWithProcessNames =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "OpenWith",
            "OpenWithHost",
            "Taskmgr"
        };

    public static bool IsStartHost(string? processName) =>
        string.Equals(processName, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase);

    public static bool IsStartOrSearch(string? processName) =>
        IsStartHost(processName) || IsSearchHost(processName);

    public static bool IsTaskbarRoot(string windowClass) =>
        TaskbarRootClasses.Contains(windowClass);

    public static bool IsExplorerMenu(string processName, string windowClass) =>
        IsExplorerMenuWindow(processName, windowClass, "#32768");

    private static bool IsExplorerClassicPopup(
        string processName, string windowClass, string rootWindowClass, string? rootProcessName) =>
        IsExplorerMenu(processName, windowClass) ||
        IsExplorerMenu(rootProcessName ?? processName, rootWindowClass);

    public static bool IsExplorerPopup(
        string processName,
        string windowClass,
        string rootWindowClass,
        string? rootProcessName = null) =>
        IsExplorerClassicPopup(processName, windowClass, rootWindowClass, rootProcessName) ||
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
        bool popupOutsideDesktop = false,
        bool taskbarMenu = false,
        bool inputPopup = false)
    {
        // Only the hit window and its root matter. The text editor usually
        // keeps foreground focus while a candidate popup is visible.
        var rootOwner = rootProcessName ?? processName;
        if (IsInputWindow(processName, windowClass) ||
            IsInputWindow(rootOwner, rootWindowClass) ||
            (inputPopup && IsInputPopup(rootOwner, rootWindowClass)))
        {
            return true;
        }

        if (IsStartHost(processName) || IsStartHost(rootProcessName) ||
            OpenWithProcessNames.Contains(processName) ||
            IsGameBar(processName) || IsGameBar(rootProcessName) ||
            IsSearchHost(processName) || IsSearchHost(rootProcessName))
        {
            return true;
        }

        var protectedMenu =
            (taskbarMenu &&
             IsExplorerClassicPopup(processName, windowClass, rootWindowClass, rootProcessName)) ||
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
        return protectedMenu ||
               shellHostedOpenWith ||
               (rootProcessName is not null &&
                IsTaskbarSurface(rootProcessName, rootWindowClass, rootWindowClass)) ||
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
        if (IsTaskbarRoot(rootWindowClass))
        {
            return true;
        }

        if (ShellFlyoutProcessNames.Contains(processName) || IsSearchHost(processName))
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

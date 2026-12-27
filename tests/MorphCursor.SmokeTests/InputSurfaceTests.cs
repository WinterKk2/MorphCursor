using MorphCursor.Core;

internal static class InputSurfaceTests
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Routing()
    {
        const string switcher = "Shell_InputSwitchTopLevelWindow";
        const string bridge = "Windows.UI.Composition.DesktopWindowContentBridge";
        const string core = "Windows.UI.Core.CoreWindow";
        static bool Hit(string process, string child, string root, string? owner = null, bool popup = false) =>
            ProtectedShellClassifier.IsProtectedSurface(process, child, root,
                rootProcessName: owner, inputPopup: popup);

        foreach (var process in new[] { "Explorer", "ctfmon", "InputSwitch", "" })
        {
            Require(Hit(process, switcher, switcher), $"input switcher: {process}");
            Require(Hit("Widget", "InputSite", switcher, process), $"hosted input switcher: {process}");
            Require(!ProtectedShellClassifier.IsSystemOverlay(process, switcher, true),
                "Win+Space must not change cursor routing outside the flyout");
        }
        Require(!Hit("Editor", switcher, switcher), "unrelated input switcher lookalike");
        Require(!Hit("explorer", "Child", "Shell_InputSwitchDismissOverlay"), "dismissal overlay");
        Require(Hit("ctfmon", "CiceroUIWndFrame", "CiceroUIWndFrame"), "floating language bar");
        Require(Hit("Widget", "Child", "#32768", "CTFMON"), "language menu");
        Require(!Hit("Editor", "Child", "CiceroUIWndFrame"), "unrelated language window");
        Require(!Hit("Editor", "#32768", "#32768"), "ordinary popup");

        Require(Hit("Editor", "Child", "MSCandUIWindow_Comment"), "legacy candidate annotations");
        foreach (var name in new[] { "SoPY_Comp", "SoPy_Comp2", "SoPy_Cand", "WeaselPanel" })
        {
            Require(Hit("Editor", name, "AppWindow"), $"in-process candidate: {name}");
            Require(Hit("Widget", "Child", name, "Editor"), $"hosted candidate: {name}");
            Require(Hit("", name, name), $"candidate with unavailable metadata: {name}");
            Require(!Hit("Editor", name + "Settings", "AppWindow"), $"partial class match: {name}");
        }
        Require(!Hit("WeaselDeployer", "WeaselPanel", "WeaselPanel", popup: true),
            "settings preview is not a candidate");

        foreach (var process in new[] { "CTFMON", "WeType_Renderer" })
            Require(ProtectedShellClassifier.MayHaveInputPopup(process), $"popup style query: {process}");
        foreach (var process in new[] { null, "", "Editor", "explorer", "wetype_renderer_helper", "WeChat" })
            Require(!ProtectedShellClassifier.MayHaveInputPopup(process), $"unnecessary style query: {process}");
        foreach (var name in new[] { "CandidateWindowClass", "Xaml_WindowedPopupClass", core,
            ProtectedShellClassifier.ExplorerIsland })
        {
            Require(Hit("Widget", bridge, name, "ctfmon", true), $"ctfmon popup: {name}");
            Require(!Hit("ctfmon", bridge, name), $"ordinary ctfmon host: {name}");
            Require(!Hit("ctfmon", bridge, name, "Editor", true), $"wrong root owner: {name}");
        }
        Require(Hit("WeType_Renderer", "Panel", "Panel", popup: true), "WeType floating panel");
        Require(Hit("Widget", "Child", "Panel", "wetype_renderer", true), "hosted WeType panel");
        Require(!Hit("wetype_renderer", "Child", "Panel", "Editor", true), "renderer child alone");
        Require(!Hit("wetype_renderer", "Child", "Panel"), "ordinary WeType window");
        foreach (var process in new[] { "ctfmon", "wetype_renderer", "SogouPY", "WeaselServer", "Editor" })
        foreach (var name in new[] { "IME", "MSCTFIME UI", "Edit", "#32770" })
            Require(!Hit(process, name, name, popup: true), $"helper or dialog: {process}/{name}");
    }
}

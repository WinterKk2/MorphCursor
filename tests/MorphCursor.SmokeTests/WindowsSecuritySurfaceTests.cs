using MorphCursor.Core;

internal static class WindowsSecuritySurfaceTests
{
    internal static void Run()
    {
        const string core = "Windows.UI.Core.CoreWindow";
        const string frame = "ApplicationFrameWindow";
        foreach (var owner in new[] { "SecHealthUI", "SecurityHealthHost", "SecurityHealthSystray",
                     "CHXSmartScreen", "smartscreen" })
        {
            Check(WindowsSecuritySurface.IsStaticOnly(owner, core, frame, "ApplicationFrameHost"),
                $"security child {owner}");
            Check(WindowsSecuritySurface.IsStaticOnly("InputSite", "Child", core, owner),
                $"security root {owner}");
            Check(WindowsSecuritySurface.IsStaticOnly(owner.ToUpperInvariant() + ".EXE", "", ""),
                $"security executable {owner}");
        }

        foreach (var host in new[] { "", "ApplicationFrameHost", "ShellExperienceHost", "ShellHost",
                     "explorer", "rundll32", "dllhost", "SystemSettings", "SecurityHealthService",
                     "MsMpEng", "SecurityHealthHostHelper", "FakeSecHealthUI", "SmartScreen.exe.bak" })
        {
            Check(!WindowsSecuritySurface.IsStaticOnly(host, core, frame),
                $"shared frame or unrelated owner {host}");
            Check(!WindowsSecuritySurface.IsStaticOnly("Widget", "Button", "#32770", host),
                $"generic dialog {host}");
            Check(!WindowsSecuritySurface.IsStaticOnly(host, "Xaml_WindowedPopupClass", "Windows.UI.Composition.DesktopWindowContentBridge"),
                $"shared popup {host}");
        }
    }

    private static void Check(bool ok, string context)
    {
        if (!ok) throw new InvalidOperationException(context);
    }
}

using System.Runtime.InteropServices;
using System.Text;

namespace MorphCursor.App.Interop;

internal static class KeycapPrivacy
{
    private static readonly uint InfoSize = (uint)Marshal.SizeOf<NativeMethods.GuiThreadInfo>();

    // Best-effort additional guard for native password controls. Custom and
    // browser controls may not expose this style, so revealing characters
    // always requires an explicit, non-persistent choice in settings.
    internal static bool CanShowLetters(nint foreground)
    {
        var info = new NativeMethods.GuiThreadInfo { Size = InfoSize };
        if (foreground == 0 || !NativeMethods.GetGUIThreadInfo(0, ref info) ||
            info.Active != foreground || info.Focus == 0) return false;
        var style = NativeMethods.GetWindowLongPtr(info.Focus, NativeMethods.GwlStyle);
        if (style == 0) return false;
        if ((style & 0x20) == 0) return true;
        var name = new StringBuilder(128);
        if (NativeMethods.GetClassName(info.Focus, name, name.Capacity) == 0) return false;
        return !name.ToString().Contains("Edit", StringComparison.OrdinalIgnoreCase);
    }
}

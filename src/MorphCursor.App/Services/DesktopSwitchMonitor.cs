using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using MorphCursor.App.Interop;

namespace MorphCursor.App.Services;

internal sealed class DesktopSwitchMonitor : IDisposable
{
    private readonly NativeMethods.WinEventProc _eventCallback;
    private nint _eventHook;
    private bool _disposed;
    private bool _secureDesktopActive;

    internal DesktopSwitchMonitor()
    {
        _eventCallback = OnDesktopSwitch;
        _secureDesktopActive = DetectSecureDesktop(initial: true);
        _eventHook = NativeMethods.SetWinEventHook(
            NativeMethods.EventSystemDesktopSwitch,
            NativeMethods.EventSystemDesktopSwitch,
            nint.Zero,
            _eventCallback,
            0,
            0,
            NativeMethods.WinEventOutOfContext |
            NativeMethods.WinEventSkipOwnProcess);
        if (_eventHook == nint.Zero)
        {
            throw new Win32Exception(
                "Unable to monitor Windows desktop switches.");
        }
    }

    internal event Action<bool>? SecureDesktopChanged;

    internal bool SecureDesktopActive => _secureDesktopActive;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_eventHook != nint.Zero)
        {
            NativeMethods.UnhookWinEvent(_eventHook);
            _eventHook = nint.Zero;
        }

        _disposed = true;
    }

    private void OnDesktopSwitch(
        nint hook,
        uint eventType,
        nint window,
        int objectId,
        int childId,
        uint eventThread,
        uint eventTime)
    {
        if (_disposed ||
            eventType != NativeMethods.EventSystemDesktopSwitch)
        {
            return;
        }

        var secureDesktopActive = DetectSecureDesktop();
        Debug.WriteLine(
            $"Desktop switch detected. Secure desktop: {secureDesktopActive}.");
        if (secureDesktopActive == _secureDesktopActive)
        {
            return;
        }

        _secureDesktopActive = secureDesktopActive;
        SecureDesktopChanged?.Invoke(secureDesktopActive);
    }

    private static bool DetectSecureDesktop(bool initial = false)
    {
        var inputDesktop = NativeMethods.OpenInputDesktop(
            0,
            inherit: false,
            NativeMethods.DesktopReadObjects);
        if (inputDesktop == nint.Zero)
        {
            // Access to Winlogon and other protected desktops can be denied to
            // an ordinary user process. During a desktop-switch event, that
            // denial itself is a safe indication that Default is not active.
            // On compatibility layers (e.g. Wine/Winlator), OpenInputDesktop can
            // fail at startup with non-access errors; avoid locking the cursor out.
            if (initial && System.Runtime.InteropServices.Marshal.GetLastWin32Error() != 5)
                return false;
            return true;
        }

        try
        {
            var name = new StringBuilder(256);
            if (!NativeMethods.GetUserObjectInformation(
                    inputDesktop,
                    NativeMethods.UoiName,
                    name,
                    (uint)(name.Capacity * sizeof(char)),
                    out _))
            {
                return !initial;
            }

            return name.Length > 0 && !name.ToString().Equals(
                "Default",
                StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            NativeMethods.CloseDesktop(inputDesktop);
        }
    }
}

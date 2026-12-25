using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace MorphCursor.App.Services;

internal static class PointerHost
{
    internal static string InstalledPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        "MorphCursor", "Accessibility", "MorphCursor.PointerHost.exe");

    // Only launch the machine-installed, Authenticode-verified display helper.
    // Windows checks its UIAccess manifest and installation location again.
    internal static Process Start(PointerChannel channel)
    {
        var path = InstalledPath;
        if (!File.Exists(path))
            throw new FileNotFoundException("尚未安装已签名的 UIAccess 组件。");
        var folder = new DirectoryInfo(Path.GetDirectoryName(path)!);
        if (((folder.Attributes | folder.Parent!.Attributes | File.GetAttributes(path)) &
             FileAttributes.ReparsePoint) != 0 || !IsTrusted(path))
            throw new InvalidOperationException("组件路径或签名未通过验证。");
        return Process.Start(new ProcessStartInfo(path, channel.Id)
        {
            UseShellExecute = true,
            WorkingDirectory = folder.FullName,
            WindowStyle = ProcessWindowStyle.Hidden,
            ErrorDialog = false
        }) ?? throw new InvalidOperationException("Windows 未能启动显示组件。");
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TrustFile
    {
        internal uint Size;
        internal string Path;
        internal nint Handle, Subject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        internal uint Size;
        internal nint Policy, Sip;
        internal uint Ui, Revocation, Choice;
        internal nint File;
        internal uint Action;
        internal nint State, Url;
        internal uint Flags, Context;
        internal nint Signatures;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(nint owner, ref Guid action, ref TrustData data);

    internal static bool IsTrusted(string path) => TrustStatus(path) == 0;

    internal static int TrustStatus(string path)
    {
        var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        var file = new TrustFile { Size = (uint)Marshal.SizeOf<TrustFile>(), Path = path };
        var data = new TrustData
        {
            Size = (uint)Marshal.SizeOf<TrustData>(),
            File = Marshal.AllocHGlobal((int)file.Size),
            Ui = 2, Choice = 1, Flags = 0x1000 // no UI, file, cache-only
        };
        try
        {
            Marshal.StructureToPtr(file, data.File, false);
            try { return WinVerifyTrust(-1, ref action, ref data); }
            finally { Marshal.DestroyStructure<TrustFile>(data.File); }
        }
        finally { Marshal.FreeHGlobal(data.File); }
    }
}

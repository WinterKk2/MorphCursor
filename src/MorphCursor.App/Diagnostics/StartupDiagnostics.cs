using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.App.Configuration;
using MorphCursor.App.Interop;
using MorphCursor.App.Services;
using MorphCursor.Core;

namespace MorphCursor.App.Diagnostics;

internal static class StartupDiagnostics
{
    // This message may be shared publicly. Do not include exception messages,
    // command line arguments, user paths, window titles or configuration data.
    internal static string Describe(string stage, Exception exception)
    {
        var cause = exception.GetBaseException();
        var code = cause is Win32Exception win32 ? $"Win32 {win32.NativeErrorCode}" : $"0x{cause.HResult:X8}";
        return $"MorphCursor {GitHubUpdates.Current} 启动失败\n" +
               $"Windows {Environment.OSVersion.Version} · {RuntimeInformation.OSArchitecture}\n" +
               $"阶段：{stage}\n错误：{cause.GetType().Name} · {code}\n\n" +
               "请将这个窗口截图发给开发者，便于排查。";
    }

    // Called before single-instance activation. No pointer takeover, hooks,
    // profile writes, autostart changes, updates or interaction with another copy.
    internal static int Check()
    {
        var stage = 11;
        try
        {
            if (NativeMethods.GetDpiForSystem() == 0) return stage;
            var foreground = NativeMethods.GetForegroundWindow();
            if (foreground != 0) _ = NativeMethods.GetDpiForWindow(foreground);

            stage = 12;
            var store = new SettingsStore();
            var settings = store.Load();
            var profiles = new PresetProfiles(settings, store.LoadProfiles());

            stage = 13;
            var window = new SettingsWindow(settings, store.UserSettingsPath, false,
                _ => false, preset => profiles.Get(preset, settings), _ => { });
            try
            {
                var root = (FrameworkElement)window.Content;
                var size = new System.Windows.Size(window.Width, window.Height);
                root.Measure(size);
                root.Arrange(new Rect(size));
                root.UpdateLayout();
                stage = 14;
                var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(root);
            }
            finally { window.Close(); }
            return 0;
        }
        catch (Exception)
        {
            return stage;
        }
    }
}

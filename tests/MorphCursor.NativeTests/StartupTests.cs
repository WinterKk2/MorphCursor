using System.ComponentModel;
using System.IO;
using MorphCursor.App.Diagnostics;
using MorphCursor.App.Interop;
using MorphCursor.App.Configuration;
using MorphCursor.Core;

internal static class StartupTests
{
    internal static void Run()
    {
        var info = StartupDiagnostics.Describe("检查运行实例", new InvalidOperationException(
            @"C:\Users\Private\settings.json", new Win32Exception(5, "secret")));
        if (!info.Contains("Win32 5") || !info.Contains("检查运行实例") ||
            info.Contains("Private") || info.Contains("secret"))
            throw new InvalidOperationException("Do not expose paths or exception messages in the startup report.");
        if (NativeMethods.LegacyDpi(0) == 0 || NativeMethods.LegacyDpi(NativeMethods.GetForegroundWindow()) == 0 ||
            NativeMethods.GetDpiForSystem() == 0 || NativeMethods.TryGetMonitorDpi(0, out _, out _))
            throw new InvalidOperationException("DPI fallback is unavailable");
        Console.WriteLine("PASS legacy monitor DPI path and redacted startup error information");
        var dir = Directory.CreateTempSubdirectory("MorphCursor.Startup.");
        try
        {
            var file = Path.Combine(dir.FullName, "settings.json");
            var fallback = Path.Combine(dir.FullName, "bundled.json");
            File.WriteAllText(fallback, """{"strokeWidth":2,"cursorSize":1.65}""");
            var store = new SettingsStore(file, fallback);
            var failures = new List<string>();
            foreach (var payload in new[] { "null", "[]", "42", "{" })
            {
                File.WriteAllText(file, payload);
                try
                {
                    if (store.Load().CursorSize != 1.65 || File.ReadAllText(file) != payload)
                        failures.Add("settings fallback " + payload);
                }
                catch (Exception ex) { failures.Add($"{payload} => {ex.GetType().Name}"); }
            }
            File.WriteAllText(store.PresetProfilesPath,
                """{"VibeMinimal":null,"SoftDot":{"cursorSize":1.4}}""");
            try
            {
                var saved = store.LoadProfiles();
                if (saved.Count != 1 || saved[CursorPreset.SoftDot].CursorSize != 1.4)
                    failures.Add("valid presets lost");
            }
            catch (Exception ex) { failures.Add("null preset => " + ex.GetType().Name); }
            if (failures.Count > 0) throw new InvalidOperationException(string.Join(", ", failures));
        }
        finally { dir.Delete(true); }
        Console.WriteLine("PASS startup with non-object settings and partial preset corruption");
    }
}

using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using MorphCursor.App.Interop;
using MorphCursor.App.Services;
using MorphCursor.Core;
using Store = MorphCursor.App.Services.SystemCursorModeService.PersistentThemeStore;

internal static class PersistentThemeTests
{
    private static readonly string[] Roles =
    [
        "Arrow", "IBeam", "Wait", "Crosshair", "UpArrow", "NWPen", "No", "SizeNS", "SizeWE",
        "SizeNWSE", "SizeNESW", "SizeAll", "Hand", "AppStarting", "Help"
    ];

    internal static void Run()
    {
        var directory = Directory.CreateTempSubdirectory("MorphCursor.ThemeTest.");
        var registryPath = $@"Software\MorphCursor.Tests.{Guid.NewGuid():N}";
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(registryPath);
            Exercise(directory.FullName, registryPath, key);
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKey(registryPath, throwOnMissingSubKey: false); }
            finally { directory.Delete(recursive: true); }
        }
        Console.WriteLine("PASS isolated static cursor install, update, rollback, session recovery and exact restore");
    }

    private static void Exercise(string directory, string registryPath, RegistryKey key)
    {
        // Mix missing values, empty strings and unexpanded paths. Leave unrelated values in place.
        key.SetValue("", "My scheme");
        key.SetValue("Scheme Source", 2, RegistryValueKind.DWord);
        key.SetValue("Arrow", @"%SystemRoot%\Cursors\aero_arrow.cur", RegistryValueKind.ExpandString);
        key.SetValue("Hand", @"C:\My theme\link.cur", RegistryValueKind.String);
        key.SetValue("IBeam", "", RegistryValueKind.String);
        key.SetValue("SizeNESW", @"%TEMP%\size.cur", RegistryValueKind.String);
        var backup = Path.Combine(directory, "installed-cursor-backup.json");
        var session = Guid.NewGuid();
        var reloads = 0;
        var failures = 0;
        void Reload()
        {
            reloads++;
            if (failures > 0)
            {
                failures--;
                throw new IOException("Simulated cursor reload failure.");
            }
        }
        Store Open() => new(directory, registryPath, Reload);
        var store = Open();
        var first = new CursorSettings();
        var second = first with { BaseStyle = CursorBaseStyle.Dot, LinkStyle = LinkCursorStyle.Hand };
        var original = Snapshot(key);
        Check(!store.Installed && !store.HasBackup, "new store");
        CheckRollback("install", () => store.Install(first, session));
        store.Install(first, session);
        Check(store.Installed && store.HasBackup && File.Exists(backup), "first installation");
        var firstFiles = ReadCursors(key, directory);
        var saved = new[] { "Arrow", "Hand", "IBeam" }.ToDictionary(name => name,
            name => new SystemCursorModeService.CursorRegistryValue(true, (string)key.GetValue(name)!,
                (int)RegistryValueKind.String));
        foreach (var name in saved.Keys) key.SetValue(name, "temporary-runtime.cur");
        Check(!store.Installed && store.Matches(new SystemCursorModeService.CursorSchemeSnapshot(saved, session)),
            "temporary runtime changes must not mask the installed theme");
        foreach (var item in saved) key.SetValue(item.Key, item.Value.Value!);
        CheckRollback("update", () => store.Install(second, session));
        CheckRollback("restore", () => store.Restore(session));
        store.Install(second, session);
        var updatedFiles = ReadCursors(key, directory);
        Check(!StringComparer.OrdinalIgnoreCase.Equals(Path.GetDirectoryName(firstFiles[0].Path),
            Path.GetDirectoryName(updatedFiles[0].Path)), "updates must use a new directory");
        Check(!firstFiles[0].Bytes.SequenceEqual(updatedFiles[0].Bytes), "updated arrow image");
        store = Open();
        store.Restore(session);
        CheckOriginal("restore after update");

        store.Install(first, session);
        var installed = Snapshot(key);
        var validBackup = File.ReadAllBytes(backup);
        var calls = reloads;
        File.WriteAllText(backup, "{");
        ExpectFailure(() => store.Install(second, session), "install with corrupt backup");
        ExpectFailure(() => store.Restore(session), "restore with corrupt backup");
        Check(reloads == calls && File.ReadAllText(backup) == "{" && installed.SequenceEqual(Snapshot(key)),
            "corrupt backup and registry must remain untouched");
        File.WriteAllBytes(backup, validBackup);
        File.Delete(ReadCursors(key, directory)[0].Path);
        store = Open();
        Check(store.HasBackup, "missing cursor must not hide the restore option");
        store.Restore(session);
        CheckOriginal("restore with missing cursor");

        void CheckOriginal(string label) =>
            Check(!store.Installed && !store.HasBackup && !File.Exists(backup) &&
                original.SequenceEqual(Snapshot(key)), label);

        void CheckRollback(string operation, Action action)
        {
            var before = Snapshot(key);
            var installedBefore = store.Installed;
            (string Path, byte[] Bytes)[] files = installedBefore ? ReadCursors(key, directory) : [];
            foreach (var failCount in new[] { 1, 2 })
            {
                var start = reloads;
                failures = failCount;
                ExpectFailure(action, operation);
                Check(reloads == start + 2 && failures == 0, $"{operation} must attempt rollback");
                if (failCount == 2)
                {
                    // The guard for an earlier process must leave this transaction for its owner.
                    store = Open();
                    var interrupted = Snapshot(key);
                    store.Recover(Guid.NewGuid());
                    Check(reloads == start + 2 && interrupted.SequenceEqual(Snapshot(key)),
                        $"{operation} recovery by unrelated session");
                    store.Recover(session);
                    Check(reloads > start + 2, $"{operation} recovery must retry reload");
                }
                Check(store.Installed == installedBefore && store.HasBackup == installedBefore &&
                    before.SequenceEqual(Snapshot(key)), $"{operation} must restore the prior scheme");
                foreach (var file in files)
                    Check(File.ReadAllBytes(file.Path).SequenceEqual(file.Bytes), $"{operation} changed {file.Path}");
                var completed = reloads;
                Open().Recover(null);
                Check(reloads == completed && before.SequenceEqual(Snapshot(key)), $"{operation} recovery repeated");
            }
        }
    }

    private static (string Name, RegistryValueKind Kind, object? Value)[] Snapshot(RegistryKey key) =>
        key.GetValueNames().Order(StringComparer.OrdinalIgnoreCase).Select(name =>
            (name, key.GetValueKind(name), key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)))
            .ToArray();

    private static (string Path, byte[] Bytes)[] ReadCursors(RegistryKey key, string directory)
    {
        var prefix = Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar;
        var paths = Roles.Select(name => Path.GetFullPath(key.GetValue(name) as string
            ?? throw new InvalidOperationException($"Missing cursor value {name}"))).ToArray();
        Check(paths.Distinct(StringComparer.OrdinalIgnoreCase).Count() == Roles.Length &&
            paths.Select(path => Path.GetDirectoryName(path)).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1,
            "expected 15 distinct cursor files in one directory");
        foreach (var path in paths)
        {
            Check(path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                path.EndsWith(".cur", StringComparison.OrdinalIgnoreCase) && File.Exists(path), $"cursor path {path}");
            var handle = NativeMethods.LoadCursorFromFile(path);
            Check(handle != 0, $"load {path}");
            NativeMethods.DestroyCursor(handle);
        }
        return paths.Select(path => (path, File.ReadAllBytes(path))).ToArray();
    }

    private static void ExpectFailure(Action action, string label)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException
            or JsonException or AggregateException) { return; }
        throw new InvalidOperationException($"Expected failure during {label}");
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }
}

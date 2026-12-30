using System.Buffers.Binary;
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
        CheckAnimationLimits();
        var directory = Directory.CreateTempSubdirectory("MorphCursor.ThemeTest.");
        var registryPath = $@"Software\MorphCursor.Tests.{Guid.NewGuid():N}";
        try
        {
            CheckEnlargedSystemCursors(directory.FullName);
            CheckSystemLoad(directory.FullName);
            using var key = Registry.CurrentUser.CreateSubKey(registryPath);
            Exercise(directory.FullName, registryPath, key);
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKey(registryPath, throwOnMissingSubKey: false); }
            finally { directory.Delete(recursive: true); }
        }
        Console.WriteLine("PASS static cursor sizes, hotspots, animation limits, install, update, rollback, session recovery and exact restore");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "LoadImageW",
        CharSet = System.Runtime.InteropServices.CharSet.Unicode, SetLastError = true)]
    private static extern nint LoadCursorImage(nint module, string path, uint type, int x, int y, uint flags);

    [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
    private static extern bool DrawIconEx(nint dc, int x, int y, nint image, int width, int height,
        uint step, nint brush, uint flags);

    // Exercise the OS cursor loader with the requested size. Only draw to a
    // private bitmap, never change the interactive system cursor scheme.
    private static (int Width, int Height, uint X, uint Y) Bounds(nint cursor)
    {
        Check(cursor != 0, "create cursor for measurement");
        try
        {
            Check(NativeMethods.GetIconInfo(cursor, out var info), "read cursor geometry");
            NativeMethods.DeleteObject(info.MaskBitmap);
            NativeMethods.DeleteObject(info.ColorBitmap);
            using var image = new System.Drawing.Bitmap(256, 256);
            using (var g = System.Drawing.Graphics.FromImage(image))
            {
                g.Clear(System.Drawing.Color.Magenta);
                var dc = g.GetHdc();
                try { Check(DrawIconEx(dc, 0, 0, cursor, 0, 0, 0, 0, 3), "draw native cursor"); }
                finally { g.ReleaseHdc(dc); }
            }
            int left = 256, top = 256, right = -1, bottom = -1;
            for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var color = image.GetPixel(x, y);
                if (color.R > 240 && color.G < 15 && color.B > 240) continue;
                left = Math.Min(left, x); right = Math.Max(right, x);
                top = Math.Min(top, y); bottom = Math.Max(bottom, y);
            }
            Check(right >= left && bottom >= top, "nonempty native cursor");
            return (right - left + 1, bottom - top + 1, info.HotspotX, info.HotspotY);
        }
        finally { NativeMethods.DestroyCursor(cursor); }
    }

    private static void CheckSystemLoad(string directory)
    {
        foreach (var (factor, dpi, baseSize) in new[] { (1.47, 120u, 80), (.74, 144u, 32) })
        {
            var settings = PresetCatalog.Create(CursorPreset.WindowsClassic) with
                { CursorSize = factor, LinkStyle = LinkCursorStyle.Hand };
            var key = SystemCursorModeService.CreateSecureThemeKey(settings, dpi);
            int request = (int)(baseSize * dpi / 96);
            var old = SystemCursorModeService.WriteSecureCursorFiles(directory, key with { MinimumSide = 0 });
            var original = Bounds(LoadCursorImage(0, old.Arrow, 2, 0, 0, 0x10));
            var enlarged = Bounds(LoadCursorImage(0, old.Arrow, 2, request, request, 0x10));
            var padded = SystemCursorModeService.WriteSecureCursorFiles(directory, key with
                { MinimumSide = SystemCursorScale.MinimumNativeSide(baseSize, dpi) });
            var actual = Bounds(LoadCursorImage(0, padded.Arrow, 2, request, request, 0x10));
            Console.WriteLine($"Native loader at {dpi} DPI, base {baseSize}, {factor}x: original {original}, forced {enlarged}, padded {actual}");
            Check(original == actual && enlarged.Height > original.Height, "native scale and hotspot compensation");
        }
    }

    private static void CheckEnlargedSystemCursors(string directory)
    {
        var settings = PresetCatalog.Create(CursorPreset.WindowsClassic) with
            { CursorSize = 1.47, LinkStyle = LinkCursorStyle.Hand };
        var key = SystemCursorModeService.CreateSecureThemeKey(settings, 120);
        byte[][] Render(int baseSize)
        {
            var paths = SystemCursorModeService.WriteSecureCursorFiles(directory, key with
                { MinimumSide = SystemCursorScale.MinimumNativeSide(baseSize, 120) });
            return [File.ReadAllBytes(paths.Arrow), File.ReadAllBytes(paths.Hand), File.ReadAllBytes(paths.IBeam)];
        }
        var original = Render(32);
        var padded = Render(80);
        for (int i = 0; i < original.Length; ++i)
        {
            Check(original[i][6] == 60 && padded[i][6] == 100 &&
                original[i].AsSpan(10, 4).SequenceEqual(padded[i].AsSpan(10, 4)), "padded CUR hotspot");
            // Directory and DIB headers occupy 62 bytes, pixel rows are bottom-up.
            for (int y = 0; y < 100; ++y)
            for (int x = 0; x < 100; ++x)
            {
                var pixel = BitConverter.ToUInt32(padded[i], 62 + ((99 - y) * 100 + x) * 4);
                if (x < 60 && y < 60)
                    Check(pixel == BitConverter.ToUInt32(original[i], 62 + ((59 - y) * 60 + x) * 4),
                        "static image must remain unchanged");
                else Check((pixel >> 24) == 0, "margin must be transparent");
            }
        }
        Console.WriteLine("PASS 125% DPI, 147% Windows Classic, base 80: identical artwork and hotspots in all 3 CUR files");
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
        // Give each role a different width, even at 96 DPI. NWPen follows the global size.
        var second = first with
        {
            CursorSize = 1.5,
            BaseStyle = CursorBaseStyle.Dot,
            LinkStyle = LinkCursorStyle.Hand,
            ShapeSizes = new CursorSizes
            {
                Arrow = .5, Text = .5625, Wait = .625, Crosshair = .6875, UpArrow = .75,
                Forbidden = .875, ResizeVertical = .9375, ResizeHorizontal = 1,
                ResizeDiagonalDown = 1.0625, ResizeDiagonalUp = 1.125, Move = 1.1875,
                Link = 1.25, AppStarting = 1.3125, Help = 1.375
            }
        };
        var original = Snapshot(key);
        Check(!store.Installed && !store.HasBackup, "new store");
        CheckRollback("install", () => store.Install(first, session));
        store.Install(first, session);
        Check(store.Installed && store.HasBackup && File.Exists(backup), "first installation");
        var firstFiles = ReadCursors(key, directory);
        CheckGeometry(firstFiles, first, customized: false);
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
        CheckGeometry(updatedFiles, second, customized: true);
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

    private static void CheckAnimationLimits()
    {
        var settings = new CursorSettings
        {
            CursorSize = 3,
            ShapeSizes = new CursorSizes { Arrow = 2, Link = 2.1, AppStarting = .75 }
        };
        bool Supports(CursorState state) => SystemCursorModeService.SupportsNativeFrame(
            new CursorSnapshot(0, 0, state, true, false, false, 0), settings, 192);
        Check(Supports(CursorState.Arrow), "256px native animation allowed");
        Check(!Supports(CursorState.Link), "oversized native link must stay static");
        Check(Supports(CursorState.AppStarting), "large global size must not block small background pointer");
        Check(!Supports(CursorState.Text), "unsupported native slot");
    }

    private static void CheckGeometry((string Path, byte[] Bytes)[] files, CursorSettings settings, bool customized)
    {
        var dpi = NativeMethods.GetDpiForSystem();
        for (var i = 0; i < Roles.Length; i++)
        {
            var role = Roles[i];
            var scale = customized && role != "NWPen" ? .5 + i / 16d : settings.CursorSize;
            var size = SystemCursorScale.ResolveCanvasSize(scale, dpi);
            var (x, y) = role switch
            {
                "Arrow" or "AppStarting" or "Help" when settings.BaseStyle != CursorBaseStyle.Dot => (1, 1),
                "Hand" when settings.LinkStyle == LinkCursorStyle.Hand => (10, 2),
                "UpArrow" => (16, 3),
                "NWPen" => (4, 26),
                _ => (16, 16)
            };
            // CUR directory hotspot coordinates and the underlying DIB width
            // and height (XOR pixels plus AND mask) must agree at system DPI.
            var data = files[i].Bytes.AsSpan();
            var side = Math.Max(size, SystemCursorModeService.CreateSecureThemeKey(settings, dpi).MinimumSide);
            if (role is "Wait" or "AppStarting")
            {
                // The old open ring had a transparent centre. Check the
                // rendered pixels, not just the .cur directory entry.
                int cx = (int)Math.Round((role == "Wait" ? 16 : 24) * size / 32d);
                int cy = (int)Math.Round((role == "Wait" ? 16 : 7) * size / 32d);
                Check(data[62 + ((side - 1 - cy) * side + cx) * 4 + 3] > 64, $"{role} line through centre");
                if (role == "Wait")
                {
                    int edge = (int)Math.Round(25 * size / 32d);
                    Check(data[62 + ((side - 1 - cy) * side + edge) * 4 + 3] == 0, "Wait has no ring");
                }
            }
            Check(BinaryPrimitives.ReadInt32LittleEndian(data[26..]) == side &&
                BinaryPrimitives.ReadInt32LittleEndian(data[30..]) == side * 2, $"{role} bitmap size");
            Check(BinaryPrimitives.ReadUInt16LittleEndian(data[10..]) == Math.Round(x * size / 32d) &&
                BinaryPrimitives.ReadUInt16LittleEndian(data[12..]) == Math.Round(y * size / 32d), $"{role} hotspot");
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

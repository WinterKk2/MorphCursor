using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;
using MorphCursor.App.Interop;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

internal sealed partial class SystemCursorModeService
{
    private static PersistentThemeStore PersistentThemes =>
        new(DataDirectory, CursorRegistryPath, ReloadSystemScheme);

    internal static bool IsThemeError(Exception ex) =>
        IsFrameError(ex) || ex is System.Security.SecurityException;

    internal (bool Installed, bool HasBackup) GetThemeStatus()
    {
        var store = PersistentThemes;
        return (store.Matches(_originalCursorScheme), store.HasBackup);
    }

    internal void ChangePersistentTheme(CursorSettings? settings)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_guard.HasExited)
                throw new InvalidOperationException("Cursor recovery guard has stopped.");
            WithRecoveryLock(() =>
            {
                // Never back up the three temporary secure-desktop files.
                Restore();
                var store = PersistentThemes;
                store.Recover(null);
                if (settings is null) store.Restore(_session);
                else store.Install(settings, _session);
            });
        }
    }

    // The single receipt is both the original backup and the write-ahead
    // journal. No separate marker can get out of sync with it. Each generation
    // is immutable until the next one has been applied and committed.
    internal sealed class PersistentThemeStore(string directory, string registryPath, Action reload)
    {
        private static readonly string[] Names =
        [
            "Arrow", "IBeam", "Wait", "Crosshair", "UpArrow", "NWPen", "No", "SizeNS", "SizeWE",
            "SizeNWSE", "SizeNESW", "SizeAll", "Hand", "AppStarting", "Help"
        ];
        private sealed record Receipt(CursorSchemeSnapshot Original, Guid? Installed,
            CursorSchemeSnapshot? Before = null, Guid? Pending = null);
        private const int MaxBytes = 256 * 1024;
        private readonly string _path = Path.Combine(directory, "installed-cursor-backup.json");
        private readonly string _root = Path.Combine(directory, "installed-cursors");
        private string Folder(Guid id) => Path.Combine(_root, id.ToString("N"));
        private string CursorPath(Guid id, string name) => Path.Combine(Folder(id), name + ".cur");
        internal bool HasBackup => File.Exists(_path);
        internal bool Installed => Matches(null);

        internal bool Matches(CursorSchemeSnapshot? runtimeOriginal)
        {
            if (!HasBackup) return false;
            try
            {
                if (Read() is not { Installed: Guid id, Before: null }) return false;
                CheckDirectory(_root);
                CheckDirectory(Folder(id));
                var current = CaptureCursorScheme(Names, null, registryPath);
                foreach (var name in Names)
                {
                    var path = CursorPath(id, name);
                    var actual = runtimeOriginal?.Values.GetValueOrDefault(name) ?? current.Values[name];
                    if (!actual.Exists || !string.Equals(actual.Value, path, StringComparison.OrdinalIgnoreCase)
                        || (File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0)
                        return false;
                }
                return true;
            }
            catch (Exception ex) when (IsThemeError(ex)) { return false; }
        }

        private static void CheckDirectory(string path)
        {
            if ((File.GetAttributes(path) & (FileAttributes.ReparsePoint | FileAttributes.Directory))
                != FileAttributes.Directory)
                throw new IOException("Unsafe cursor directory.");
        }

        private Receipt? Read()
        {
            CheckDirectory(directory);
            if (!HasBackup) return null;
            if ((File.GetAttributes(_path) & (FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0 ||
                new FileInfo(_path).Length > MaxBytes)
                throw new InvalidOperationException("Invalid cursor receipt.");
            var receipt = JsonSerializer.Deserialize<Receipt>(File.ReadAllBytes(_path), BackupJsonOptions);
            if (receipt?.Original is null ||
                (receipt.Before is null && (receipt.Installed is null || receipt.Pending is not null)) ||
                (receipt.Before is not null && receipt.Before.Session is null) ||
                (receipt.Pending.HasValue && receipt.Pending == receipt.Installed))
                throw new InvalidOperationException("Incomplete cursor receipt.");
            ValidateSnapshot(receipt.Original, Names);
            if (receipt.Before != null) ValidateSnapshot(receipt.Before, Names);
            return receipt;
        }

        internal void Install(CursorSettings settings, Guid session) => Change(settings, session);
        internal void Restore(Guid session) => Change(null, session);

        private void Change(CursorSettings? settings, Guid session)
        {
            Directory.CreateDirectory(directory);
            var previous = Read();
            if (previous?.Before != null || (previous is null && settings is null))
                throw new InvalidOperationException("No usable cursor backup.");
            var before = CaptureCursorScheme(Names, session, registryPath);
            var original = previous?.Original ?? before with { Session = null };
            Guid? next = settings == null ? null : Guid.NewGuid();
            var journal = new Receipt(original, previous?.Installed, before, next);
            SaveAtomic(_path, journal, MaxBytes);
            try
            {
                var target = original;
                if (next is Guid id)
                {
                    Directory.CreateDirectory(_root);
                    CheckDirectory(_root);
                    Directory.CreateDirectory(Folder(id));
                    CheckDirectory(Folder(id));
                    SavePersistentThemeFiles(settings!.Normalize(), Folder(id));
                    target = new CursorSchemeSnapshot(Names.ToDictionary(name => name,
                        name => new CursorRegistryValue(true, CursorPath(id, name), (int)RegistryValueKind.String)));
                }
                Apply(target);
                Commit(original, next);
            }
            catch
            {
                // Rollback may itself fail. In that case keep both generations
                // and the journal so the guard or next startup can retry.
                Recover(session);
                throw;
            }
            Cleanup(previous?.Installed);
        }

        private void Apply(CursorSchemeSnapshot snapshot)
        {
            RestoreCursorRegistry(snapshot, Names, registryPath);
            reload();
        }

        private void Commit(CursorSchemeSnapshot original, Guid? installed)
        {
            if (installed.HasValue) SaveAtomic(_path, new Receipt(original, installed), MaxBytes);
            else File.Delete(_path);
        }

        internal void Recover(Guid? session)
        {
            if (!HasBackup || Read() is not { Before: { } before } journal ||
                (session.HasValue && session != before.Session)) return;
            Apply(before);
            Commit(journal.Original, journal.Installed);
            Cleanup(journal.Pending);
        }

        private void Cleanup(Guid? generation)
        {
            if (generation is not Guid id) return;
            try
            {
                CheckDirectory(_root);
                CheckDirectory(Folder(id));
                foreach (var name in Names)
                {
                    File.Delete(CursorPath(id, name));
                    File.Delete(CursorPath(id, name) + ".tmp");
                }
                Directory.Delete(Folder(id));
            }
            catch (Exception ex) when (IsThemeError(ex)) { Debug.WriteLine(ex); }
        }
    }

    private static void SavePersistentThemeFiles(CursorSettings settings, string folder)
    {
        var dpi = NativeMethods.GetDpiForSystem();
        var colors = NativeColors.From(settings) with { MinimumSide = MinimumNativeSide(dpi) };
        var arrowTip = settings.BaseStyle == CursorBaseStyle.Dot ? 16 : 1;
        var handTipX = settings.LinkStyle == LinkCursorStyle.Hand ? 10 : 16;
        var handTipY = settings.LinkStyle == LinkCursorStyle.Hand ? 2 : 16;

        void Save(string name, CursorState state, int hotspotX, int hotspotY, Action<Graphics, NativeColors> draw) =>
            SaveThemeCursor(Path.Combine(folder, name + ".cur"), colors,
                SystemCursorScale.ResolveCanvasSize(settings.SizeFor(state), dpi), hotspotX, hotspotY, draw,
                durable: true);
        void Base(Graphics graphics, NativeColors color) =>
            DrawBase(graphics, color, settings.BaseStyle, settings.StrokeWidth);

        Save("Arrow", CursorState.Arrow, arrowTip, arrowTip, Base);
        Save("IBeam", CursorState.Text, 16, 16, (g, c) => DrawIBeam(g, c, settings.StrokeWidth));
        Save("Wait", CursorState.Wait, 16, 16, (g, c) => DrawBusyLine(g, c, settings.StrokeWidth, 16, 16, 4.5f, 0));
        Save("Crosshair", CursorState.Crosshair, 16, 16, (g, c) => DrawCrosshair(g, c, settings.StrokeWidth));
        Save("UpArrow", CursorState.UpArrow, 16, 3, (g, c) =>
        {
            using var arrow = new GraphicsPath();
            arrow.AddPolygon([new PointF(16, 3), new PointF(25, 14), new PointF(18, 12),
                new PointF(18, 25), new PointF(14, 25), new PointF(14, 12), new PointF(7, 14)]);
            FillOutlined(g, arrow, c, (float)settings.StrokeWidth);
        });
        Save("NWPen", CursorState.Unknown, 4, 26, (g, c) =>
        {
            using var pencil = new GraphicsPath();
            pencil.AddPolygon([new PointF(4, 26), new PointF(6, 20), new PointF(21, 5),
                new PointF(25, 9), new PointF(10, 24)]);
            FillOutlined(g, pencil, c, (float)settings.StrokeWidth);
        });
        Save("No", CursorState.Forbidden, 16, 16, (g, c) => DrawForbidden(g, c, settings.StrokeWidth));
        Save("SizeNS", CursorState.ResizeVertical, 16, 16, (g, c) => DrawResize(g, c, settings.StrokeWidth, 90));
        Save("SizeWE", CursorState.ResizeHorizontal, 16, 16, (g, c) => DrawResize(g, c, settings.StrokeWidth, 0));
        Save("SizeNWSE", CursorState.ResizeDiagonalDown, 16, 16, (g, c) => DrawResize(g, c, settings.StrokeWidth, 45));
        Save("SizeNESW", CursorState.ResizeDiagonalUp, 16, 16, (g, c) => DrawResize(g, c, settings.StrokeWidth, -45));
        Save("SizeAll", CursorState.Move, 16, 16, (g, c) => DrawMove(g, c, settings.StrokeWidth));
        Save("Hand", CursorState.Link, handTipX, handTipY,
            (g, c) => DrawLinkCursor(g, c, settings.LinkStyle, settings.StrokeWidth));
        Save("AppStarting", CursorState.AppStarting, arrowTip, arrowTip, (g, c) =>
        {
            Base(g, c);
            DrawBusyLine(g, c, settings.StrokeWidth, 24, 7, 2.75f, 35);
        });
        Save("Help", CursorState.Help, arrowTip, arrowTip,
            (g, c) => DrawHelp(g, c, settings.BaseStyle, settings.StrokeWidth));
    }
}

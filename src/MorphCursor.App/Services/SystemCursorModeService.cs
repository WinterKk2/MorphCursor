using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using MorphCursor.App.Interop;
using MorphCursor.App.Rendering;
using MorphCursor.Core;

namespace MorphCursor.App.Services;

internal sealed partial class SystemCursorModeService : IDisposable
{
    private const string CursorRegistryPath = @"Control Panel\Cursors";
    private static readonly string[] SecureDesktopCursorValues =
    [
        "Arrow",
        "Hand",
        "IBeam"
    ];
    private static readonly JsonSerializerOptions BackupJsonOptions = new()
    {
        WriteIndented = true
    };
    private static readonly int[] SystemCursorIds =
    [
        NativeMethods.IdcArrow,
        NativeMethods.IdcIBeam,
        NativeMethods.IdcWait,
        NativeMethods.IdcCross,
        NativeMethods.IdcUpArrow,
        NativeMethods.IdcSizeNwSe,
        NativeMethods.IdcSizeNeSw,
        NativeMethods.IdcSizeWe,
        NativeMethods.IdcSizeNs,
        NativeMethods.IdcSizeAll,
        NativeMethods.IdcNo,
        NativeMethods.IdcHand,
        NativeMethods.IdcAppStarting,
        NativeMethods.IdcHelp
    ];

    private readonly object _sync = new();
    private static readonly string DataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MorphCursor");
    private static readonly string SecureCursorDirectory = Path.Combine(DataDirectory, "secure-desktop-cursors");
    private static readonly string BackupPath = Path.Combine(DataDirectory, "cursor-scheme-backup.json");
    private readonly Guid _session = Guid.NewGuid();
    private readonly Process _guard;
    private SystemCursorMode _mode;
    private ThemeKey? _themeKey;
    private ShellCursorAnimator? _animator;
    private readonly NativeFrameBuffer _nativeFrames = new();
    private CursorSettings? _animationSettings;
    private readonly FrameRetry _nativeRetry = new();
    private SecureThemeKey? _secureThemeKey;
    private CursorSchemeSnapshot? _originalCursorScheme;
    private bool _disposed;

    internal Guid Session => _session;

    public SystemCursorModeService(Action? guardLost = null, Guid? previousSession = null)
    {
        if (!previousSession.HasValue)
            RecoverOrphanedCursorScheme();
        _guard = CursorRecoveryGuard.Start(_session);
        if (previousSession.HasValue && File.Exists(BackupPath))
        {
            // Keep the static theme displayed while taking over the original
            // snapshot. The old guard ignores a backup owned by this session.
            var snapshot = JsonSerializer.Deserialize<CursorSchemeSnapshot>(
                File.ReadAllText(BackupPath), BackupJsonOptions);
            if (snapshot?.Session != previousSession)
                throw new InvalidOperationException("Unexpected cursor backup owner.");
            ValidateSnapshot(snapshot);
            _originalCursorScheme = snapshot with { Session = _session };
            SaveCursorSchemeBackup(_originalCursorScheme);
            _mode = SystemCursorMode.ShellTheme;
        }
        if (guardLost is not null)
        {
            _guard.Exited += (_, _) => guardLost();
            _guard.EnableRaisingEvents = true;
        }
    }

    internal void CompleteHandoff()
    {
        lock (_sync)
        {
            StopShellAnimation();
            _originalCursorScheme = null;
            _mode = SystemCursorMode.Original;
        }
    }

    internal string CurrentMode
    {
        get
        {
            lock (_sync)
            {
                return _mode.ToString();
            }
        }
    }

    public void ApplyHidden(
        CursorSettings settings,
        uint targetDpi = 0,
        bool deferSecureSchemeSync = false)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            StopShellAnimation();
            var key = CreateSecureThemeKey(settings, targetDpi);
            if (_mode == SystemCursorMode.Hidden &&
                (!deferSecureSchemeSync || _originalCursorScheme is not null) &&
                _secureThemeKey == key)
            {
                return;
            }

            try
            {
                var reloaded = false;
                if (!deferSecureSchemeSync || _originalCursorScheme is null)
                {
                    reloaded = EnsureSecureDesktopScheme(settings, key);
                }

                if (reloaded || _mode != SystemCursorMode.Hidden)
                {
                    foreach (var cursorId in SystemCursorIds)
                    {
                        HideSlot(cursorId);
                    }

                    _mode = SystemCursorMode.Hidden;
                    _themeKey = null;
                }
            }
            catch
            {
                RestoreOriginalCursorScheme();
                _mode = SystemCursorMode.Original;
                throw;
            }
        }
    }

    public void SyncSecureDesktopScheme(
        CursorSettings settings,
        uint targetDpi = 0)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_mode != SystemCursorMode.Hidden)
            {
                return;
            }

            if (!EnsureSecureDesktopScheme(settings, CreateSecureThemeKey(settings, targetDpi)))
                return;
            foreach (var cursorId in SystemCursorIds)
            {
                HideSlot(cursorId);
            }
        }
    }

    public void ApplyShellTheme(
        CursorSettings settings,
        uint targetDpi = 0,
        bool animate = false)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var key = CreateThemeKey(settings, targetDpi);
            // Moving between monitors must not rewrite the registry or reload
            // the secure desktop scheme. Only the live image follows window DPI.
            var secureKey = CreateSecureThemeKey(settings, 0);
            // Size limits apply to the active slot, not the entire theme.
            var next = animate ? settings : null;
            if (_mode == SystemCursorMode.ShellTheme && _themeKey == key && _secureThemeKey == secureKey)
            {
                // Changing animation parameters or crossing into a static
                // popup does not change the installed shape set. Restore
                // only the slot that actually had a moving frame.
                if (next == null && _animationSettings != null)
                {
                    if (_animator is { ActiveId: not 0 } active)
                        RestoreShellSlot(active.ActiveId, settings, key);
                    StopShellAnimation();
                }
                _animationSettings = next;
                return;
            }

            StopShellAnimation();
            var systemDpi = key.SystemDpi;
            var colors = NativeColors.From(settings) with { MinimumSide = key.MinimumSide };
            int Size(CursorState state) => SystemCursorScale.ResolveCanvasSize(settings.SizeFor(state), systemDpi);

            try
            {
                EnsureSecureDesktopScheme(settings, secureKey);
                // Cover every ID hidden by ApplyHidden. This also avoids a
                // reload of the original scheme between the two display modes.
                var tip = settings.BaseStyle == CursorBaseStyle.Dot ? 16 : 1;
                void Base(Graphics graphics, NativeColors color) =>
                    DrawBase(graphics, color, settings.BaseStyle, settings.StrokeWidth);

                RestoreShellSlot(NativeMethods.IdcArrow, settings, key);
                Install(NativeMethods.IdcUpArrow, CreateThemeCursor(colors, Size(CursorState.UpArrow), tip, tip, Base));
                Install(NativeMethods.IdcWait, CreateThemeCursor(colors, Size(CursorState.Wait), 16, 16,
                    (g, c) => DrawBusyLine(g, c, settings.StrokeWidth, 16, 16, 4.5f, 0)));
                RestoreShellSlot(NativeMethods.IdcAppStarting, settings, key);
                RestoreShellSlot(NativeMethods.IdcHand, settings, key);
                Install(
                    NativeMethods.IdcIBeam,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.Text),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawIBeam(
                            graphics,
                            color,
                            settings.StrokeWidth)));
                Install(
                    NativeMethods.IdcNo,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.Forbidden),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawForbidden(
                            graphics,
                            color,
                            settings.StrokeWidth)));
                Install(
                    NativeMethods.IdcCross,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.Crosshair),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawCrosshair(
                            graphics,
                            color,
                            settings.StrokeWidth)));
                Install(
                    NativeMethods.IdcHelp,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.Help),
                        hotspotX: settings.BaseStyle == CursorBaseStyle.Dot ? 16 : 1,
                        hotspotY: settings.BaseStyle == CursorBaseStyle.Dot ? 16 : 1,
                        (graphics, color) => DrawHelp(
                            graphics,
                            color,
                            settings.BaseStyle,
                            settings.StrokeWidth)));
                Install(
                    NativeMethods.IdcSizeWe,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.ResizeHorizontal),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawResize(
                            graphics,
                            color,
                            settings.StrokeWidth,
                            0)));
                Install(
                    NativeMethods.IdcSizeNs,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.ResizeVertical),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawResize(
                            graphics,
                            color,
                            settings.StrokeWidth,
                            90)));
                Install(
                    NativeMethods.IdcSizeNwSe,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.ResizeDiagonalDown),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawResize(
                            graphics,
                            color,
                            settings.StrokeWidth,
                            45)));
                Install(
                    NativeMethods.IdcSizeNeSw,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.ResizeDiagonalUp),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawResize(
                            graphics,
                            color,
                            settings.StrokeWidth,
                            -45)));
                Install(
                    NativeMethods.IdcSizeAll,
                    CreateThemeCursor(
                        colors,
                        Size(CursorState.Move),
                        hotspotX: 16,
                        hotspotY: 16,
                        (graphics, color) => DrawMove(
                            graphics,
                            color,
                            settings.StrokeWidth)));

                _mode = SystemCursorMode.ShellTheme;
                _themeKey = key;
                _animationSettings = next;
            }
            catch
            {
                RestoreOriginalCursorScheme();
                _mode = SystemCursorMode.Original;
                _themeKey = null;
                throw;
            }
        }
    }

    private void StopShellAnimation()
    {
        _animationSettings = null;
        _nativeRetry.Reset();
        ClearNativeFrames();
    }

    private void ClearNativeFrames()
    {
        _animator?.Reset();
        _nativeFrames.Clear();
    }

    internal bool ShowingShellTheme => _mode == SystemCursorMode.ShellTheme;

    internal static bool SupportsNativeFrame(CursorSnapshot snapshot, CursorSettings settings, uint dpi) =>
        ShellCursorAnimator.Slot(snapshot) != 0 &&
        ShellCursorAnimator.FrameSize(settings, dpi, snapshot.State) <= PointerChannel.MaxSide;

    internal bool CanAnimate(CursorSnapshot snapshot)
    {
        lock (_sync)
        {
            return !_disposed && ShowingShellTheme && !_nativeRetry.Waiting &&
                _animationSettings is { } settings && _themeKey is { } key &&
                SupportsNativeFrame(snapshot, settings, key.SystemDpi);
        }
    }

    // Called on the render dispatcher. No registry, file or cursor-scheme
    // reload on this path. Never install a frame during handoff or recovery.
    internal bool UpdateShellFrame(CursorSnapshot snapshot, long now, float delta, FinderFrame finding = default)
    {
        lock (_sync)
        {
            if (_disposed || _mode != SystemCursorMode.ShellTheme ||
                _animationSettings is not { } settings || _themeKey is not { } key)
                return false;

            if (_nativeRetry.Waiting && !_nativeRetry.TryResume(Environment.TickCount64)) return false;

            try
            {
                var supported = SupportsNativeFrame(snapshot, settings, key.SystemDpi);
                if (_animator is { ActiveId: not 0 } active &&
                    (!supported || active.ActiveId != ShellCursorAnimator.Slot(snapshot)))
                {
                    // Release the old pose even when the next shape is static.
                    RestoreShellSlot(active.ActiveId, settings, key);
                    active.Reset();
                }
                if (!supported) return false;
                _nativeFrames.MinimumSide = key.MinimumSide;
                _animator ??= new ShellCursorAnimator();
                var moving = _animator.Step(snapshot, settings, key.SystemDpi, now, delta,
                    _nativeFrames.Present, finding);
                _nativeRetry.Reset();
                return moving;
            }
            catch (Exception ex) when (IsFrameError(ex))
            {
                // A failed optional frame should not disable cursor recovery
                // or make the last visible native image transparent.
                Debug.WriteLine($"Native animation deferred: {ex.Message}");
                _nativeRetry.Block(Environment.TickCount64);
                var last = _animator?.ActiveId ?? 0;
                ClearNativeFrames();
                if (last != 0)
                {
                    try { RestoreShellSlot(last, settings, key); }
                    catch (Exception restore) when (IsFrameError(restore)) { Debug.WriteLine(restore); }
                }
                return false;
            }
        }
    }

    private static bool IsFrameError(Exception ex) =>
        CursorRecoveryGuard.IsRecoveryError(ex) || ex is ExternalException or ArgumentException
            or NotSupportedException or OutOfMemoryException;

    private static void RestoreShellSlot(int id, CursorSettings settings, ThemeKey key)
    {
        var dpi = key.SystemDpi;
        var state = id switch
        {
            NativeMethods.IdcHand => CursorState.Link,
            NativeMethods.IdcAppStarting => CursorState.AppStarting,
            _ => CursorState.Arrow
        };
        var size = SystemCursorScale.ResolveCanvasSize(settings.SizeFor(state), dpi);
        var colors = NativeColors.From(settings) with { MinimumSide = key.MinimumSide };
        if (id == NativeMethods.IdcHand)
        {
            var hand = settings.LinkStyle == LinkCursorStyle.Hand;
            Install(id, CreateThemeCursor(colors, size, hand ? 10 : 16, hand ? 2 : 16,
                (g, c) => DrawLinkCursor(g, c, settings.LinkStyle, settings.StrokeWidth)));
            return;
        }
        var tip = settings.BaseStyle == CursorBaseStyle.Dot ? 16 : 1;
        if (id == NativeMethods.IdcAppStarting)
        {
            Install(id, CreateThemeCursor(colors, size, tip, tip,
                (g, c) =>
                {
                    DrawBase(g, c, settings.BaseStyle, settings.StrokeWidth);
                    DrawBusyLine(g, c, settings.StrokeWidth, 24, 7, 2.75f, 35);
                }));
            return;
        }
        Install(id, CreateThemeCursor(colors, size, tip, tip,
            (g, c) => DrawBase(g, c, settings.BaseStyle, settings.StrokeWidth)));
    }

    public void Restore()
    {
        lock (_sync)
        {
            if (_mode == SystemCursorMode.Original &&
                _originalCursorScheme is null)
            {
                return;
            }

            RestoreOriginalCursorScheme();
            _mode = SystemCursorMode.Original;
            _themeKey = null;
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            if (_mode != SystemCursorMode.Original ||
                _originalCursorScheme is not null)
            {
                RestoreOriginalCursorScheme();
                _mode = SystemCursorMode.Original;
            }

            _guard.Dispose();
            _nativeFrames.Dispose();
            _imageProbe.Dispose();
            _disposed = true;
        }
    }

    internal static nint CreateTransparentCursor()
    {
        const int size = 32;
        var planeBytes = size * size / 8;
        var andPlane = new byte[planeBytes];
        Array.Fill(andPlane, (byte)0xFF);
        var xorPlane = new byte[planeBytes];
        var cursor = NativeMethods.CreateCursor(
            nint.Zero,
            0,
            0,
            size,
            size,
            andPlane,
            xorPlane);
        if (cursor == nint.Zero)
        {
            throw new Win32Exception(
                "Unable to create a transparent system cursor.");
        }

        return cursor;
    }

    private static nint CreateThemeCursor(
        NativeColors colors,
        int canvasSize,
        double hotspotX,
        double hotspotY,
        Action<Graphics, NativeColors> draw)
    {
        using var bitmap = CreateThemeBitmap(
            colors,
            canvasSize,
            draw);

        var scale = canvasSize / 32d;
        return CreateBitmapCursor(bitmap, (int)Math.Round(hotspotX * scale), (int)Math.Round(hotspotY * scale));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, SizeImage;
        public int XPelsPerMeter, YPelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateDIBSection(nint dc, ref BitmapInfoHeader header,
        uint usage, out nint bits, nint section, uint offset);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern nint CreateBitmap(int width, int height, uint planes, uint depth, nint bits);

    // CreateIconIndirect copies both bitmaps. Keep only one pair of staging
    // bitmaps per animation under _sync. Windows still owns each installed
    // cursor independently of subsequent frames, resizing or mode changes.
    internal sealed class NativeFrameBuffer : IDisposable
    {
        private NativeMethods.IconInfo _info;
        private nint _bits;
        private int _size;
        internal int MinimumSide { get; set; }
        internal Action<int, BitmapSource, int> Present { get; }

        internal NativeFrameBuffer() =>
            Present = (id, bitmap, hotspot) => Install(id, CreateCursor(bitmap, hotspot));

        private void Resize(int size)
        {
            Clear();
            var header = new BitmapInfoHeader
            {
                Size = (uint)Marshal.SizeOf<BitmapInfoHeader>(), Width = size, Height = -size,
                Planes = 1, BitCount = 32
            };
            try
            {
                _info.ColorBitmap = CreateDIBSection(0, ref header, 0, out _bits, 0, 0);
                if (_info.ColorBitmap == 0 || _bits == 0) throw new Win32Exception();
                _info.MaskBitmap = CreateBitmap(size, size, 1, 1, 0);
                if (_info.MaskBitmap == 0) throw new Win32Exception();
                _size = size;
            }
            catch
            {
                Clear();
                throw;
            }
        }

        internal unsafe nint CreateCursor(BitmapSource image, int hotspot)
        {
            int size = image.PixelWidth;
            if (size is < 1 or > PointerChannel.MaxSide || image.PixelHeight != size ||
                image.Format != System.Windows.Media.PixelFormats.Pbgra32 || (uint)hotspot >= size)
                throw new ArgumentException("Invalid cursor frame.");
            // Match the static .cur padding for enlarged Windows schemes.
            // Keep the rendered pixels and hotspot at their original size.
            int side = Math.Max(size, Math.Clamp(MinimumSide, 0, PointerChannel.MaxSide));
            if (_size != side) Resize(side);
            var pixels = new Span<uint>((void*)_bits, side * side);
            if (side != size) pixels.Clear();
            _info.HotspotX = _info.HotspotY = (uint)hotspot;
            image.CopyPixels(System.Windows.Int32Rect.Empty, _bits, side * side * 4, side * 4);
            // CreateIconIndirect premultiplies the color plane itself. Undo
            // WPF's multiplication for translucent pixels only, in place.
            Unpremultiply(pixels);
            var cursor = NativeMethods.CreateIconIndirect(ref _info);
            if (cursor == 0) throw new Win32Exception();
            return cursor;
        }

        internal static void Unpremultiply(Span<uint> pixels)
        {
            // Most of the native canvas is transparent padding. The runtime
            // can skip these runs in vector-sized blocks without sampling.
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i] == 0)
                {
                    int next = pixels[i..].IndexOfAnyExcept(0u);
                    if (next < 0) break;
                    i += next;
                }
                uint pixel = pixels[i], alpha = pixel >> 24;
                if (alpha is 0 or 255) continue;
                uint half = alpha / 2;
                uint r = (((pixel >> 16) & 255) * 255 + half) / alpha;
                uint g = (((pixel >> 8) & 255) * 255 + half) / alpha;
                uint b = ((pixel & 255) * 255 + half) / alpha;
                pixels[i] = (alpha << 24) | (r << 16) | (g << 8) | b;
            }
        }

        internal void Clear()
        {
            if (_info.ColorBitmap != 0) NativeMethods.DeleteObject(_info.ColorBitmap);
            if (_info.MaskBitmap != 0) NativeMethods.DeleteObject(_info.MaskBitmap);
            _info = default;
            _bits = 0;
            _size = 0;
        }

        public void Dispose() => Clear();
    }

    internal static nint CreateBitmapCursor(Bitmap bitmap, int x, int y)
    {
        var icon = bitmap.GetHicon();
        try
        {
            if (!NativeMethods.GetIconInfo(icon, out var iconInfo))
            {
                throw new Win32Exception();
            }

            try
            {
                iconInfo.IsIcon = false;
                iconInfo.HotspotX = (uint)Math.Clamp(x, 0, bitmap.Width - 1);
                iconInfo.HotspotY = (uint)Math.Clamp(y, 0, bitmap.Height - 1);
                var cursor = NativeMethods.CreateIconIndirect(ref iconInfo);
                if (cursor == nint.Zero)
                {
                    throw new Win32Exception();
                }

                return cursor;
            }
            finally
            {
                if (iconInfo.ColorBitmap != nint.Zero)
                {
                    NativeMethods.DeleteObject(iconInfo.ColorBitmap);
                }

                if (iconInfo.MaskBitmap != nint.Zero)
                {
                    NativeMethods.DeleteObject(iconInfo.MaskBitmap);
                }
            }
        }
        finally
        {
            NativeMethods.DestroyIcon(icon);
        }
    }

    private static Bitmap CreateThemeBitmap(
        NativeColors colors,
        int canvasSize,
        Action<Graphics, NativeColors> draw)
    {
        var side = Math.Max(canvasSize, colors.MinimumSide);
        var bitmap = new Bitmap(
            side,
            side,
            PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.Transparent);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        var scale = canvasSize / 32f;
        graphics.ScaleTransform(scale, scale);
        draw(graphics, colors);
        return bitmap;
    }

    private bool EnsureSecureDesktopScheme(
        CursorSettings settings,
        SecureThemeKey key)
    {
        if (_secureThemeKey == key &&
            _originalCursorScheme is not null)
        {
            return false;
        }

        if (_originalCursorScheme is null)
        {
            if (_guard.HasExited)
                throw new InvalidOperationException("Cursor recovery guard has stopped.");
            var original = CaptureCursorScheme();
            SaveCursorSchemeBackup(original);
            _originalCursorScheme = original;
        }

        var (arrowPath, handPath, iBeamPath) = WriteSecureCursorFiles(SecureCursorDirectory, key);

        using var cursorKey = Registry.CurrentUser.OpenSubKey(
            CursorRegistryPath,
            writable: true)
            ?? throw new InvalidOperationException(
                "The Windows cursor registry key is unavailable.");
        cursorKey.SetValue(
            "Arrow",
            arrowPath,
            RegistryValueKind.String);
        cursorKey.SetValue(
            "Hand",
            handPath,
            RegistryValueKind.String);
        cursorKey.SetValue(
            "IBeam",
            iBeamPath,
            RegistryValueKind.String);

        // The secure desktop reloads the configured cursor scheme instead of
        // sharing the transparent HCURSOR table from the interactive desktop.
        // Persisting only these three themed files lets it show a native
        // MorphCursor fallback without placing an overlay on that desktop.
        ReloadSystemScheme();
        _secureThemeKey = key;
        return true;
    }

    internal static (string Arrow, string Hand, string IBeam) WriteSecureCursorFiles(string directory, SecureThemeKey key)
    {
        var colors = new NativeColors(ParseColor(key.Colors.Fill), ParseColor(key.Colors.Outline), key.MinimumSide);
        Directory.CreateDirectory(directory);

        var arrowPath = Path.Combine(
            directory,
            "arrow.cur");
        var handPath = Path.Combine(
            directory,
            "hand.cur");
        var iBeamPath = Path.Combine(
            directory,
            "ibeam.cur");

        SaveThemeCursor(
            arrowPath,
            colors,
            key.ArrowSize,
            key.BaseStyle == CursorBaseStyle.Dot ? 16 : 1,
            key.BaseStyle == CursorBaseStyle.Dot ? 16 : 1,
            (graphics, color) =>
                DrawBase(
                    graphics,
                    color,
                    key.BaseStyle,
                    key.StrokeWidth));
        SaveThemeCursor(
            handPath,
            colors,
            key.LinkSize,
            key.LinkStyle == LinkCursorStyle.Hand ? 10 : 16,
            key.LinkStyle == LinkCursorStyle.Hand ? 2 : 16,
            (graphics, color) =>
                DrawLinkCursor(
                    graphics,
                    color,
                    key.LinkStyle,
                    key.StrokeWidth));
        SaveThemeCursor(
            iBeamPath,
            colors,
            key.TextSize,
            16,
            16,
            (graphics, color) =>
                DrawIBeam(
                    graphics,
                    color,
                    key.StrokeWidth));

        return (arrowPath, handPath, iBeamPath);
    }

    private static int MinimumNativeSide(uint dpi)
    {
        try
        {
            using var cursors = Registry.CurrentUser.OpenSubKey(CursorRegistryPath, writable: false);
            var size = cursors?.GetValue("CursorBaseSize") is int value && value is >= 32 and <= 256
                ? value : 32;
            return SystemCursorScale.MinimumNativeSide(size, dpi);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return SystemCursorScale.MinimumNativeSide(32, dpi);
        }
    }

    // Only these three files are installed temporarily. Compare their actual
    // pixel sizes so unrelated shape edits never force a system scheme reload.
    internal static SecureThemeKey CreateSecureThemeKey(CursorSettings settings, uint targetDpi)
    {
        var dpi = targetDpi == 0 ? NativeMethods.GetDpiForSystem() : targetDpi;
        int Size(CursorState state) => SystemCursorScale.ResolveCanvasSize(settings.SizeFor(state), dpi);
        return new SecureThemeKey(settings.BaseStyle, settings.LinkStyle, CursorColors.Resolve(settings),
            settings.StrokeWidth, Size(CursorState.Arrow), Size(CursorState.Link), Size(CursorState.Text),
            MinimumNativeSide(dpi));
    }

    private static ThemeKey CreateThemeKey(
        CursorSettings settings,
        uint targetDpi)
    {
        var systemDpi = targetDpi == 0
            ? NativeMethods.GetDpiForSystem()
            : targetDpi;
        return new ThemeKey(
            settings.Preset,
            settings.BaseStyle,
            settings.LinkStyle,
            CursorColors.Resolve(settings),
            settings.StrokeWidth,
            settings.CursorSize,
            settings.ShapeSizes,
            systemDpi, MinimumNativeSide(systemDpi));
    }

    private static void SaveThemeCursor(
        string path,
        NativeColors colors,
        int canvasSize,
        int hotspotX,
        int hotspotY,
        Action<Graphics, NativeColors> draw,
        bool durable = false)
    {
        using var bitmap = CreateThemeBitmap(
            colors,
            canvasSize,
            draw);
        var scale = canvasSize / 32d;
        var scaledHotspotX = Math.Clamp(
            (int)Math.Round(hotspotX * scale),
            0,
            canvasSize - 1);
        var scaledHotspotY = Math.Clamp(
            (int)Math.Round(hotspotY * scale),
            0,
            canvasSize - 1);

        var temporaryPath = path + ".tmp";
        using (var stream = File.Create(temporaryPath))
        using (var writer = new BinaryWriter(stream))
        {
            WriteCursorFile(
                writer,
                bitmap,
                scaledHotspotX,
                scaledHotspotY);
            if (durable)
            {
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }
        }

        File.Move(temporaryPath, path, overwrite: true);
        var loaded = NativeMethods.LoadCursorFromFile(path);
        if (loaded == nint.Zero)
        {
            throw new Win32Exception(
                $"Windows could not load the generated cursor file: {path}");
        }

        NativeMethods.DestroyCursor(loaded);
    }

    private static void WriteCursorFile(
        BinaryWriter writer,
        Bitmap bitmap,
        int hotspotX,
        int hotspotY)
    {
        var width = bitmap.Width;
        var height = bitmap.Height;
        var maskStride = ((width + 31) / 32) * 4;
        var xorBytes = width * height * 4;
        var maskBytes = maskStride * height;
        const int bitmapHeaderBytes = 40;
        var imageBytes = bitmapHeaderBytes + xorBytes + maskBytes;

        writer.Write((ushort)0);
        writer.Write((ushort)2);
        writer.Write((ushort)1);
        writer.Write(width >= 256 ? (byte)0 : (byte)width);
        writer.Write(height >= 256 ? (byte)0 : (byte)height);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)hotspotX);
        writer.Write((ushort)hotspotY);
        writer.Write((uint)imageBytes);
        writer.Write((uint)22);

        writer.Write((uint)bitmapHeaderBytes);
        writer.Write(width);
        writer.Write(height * 2);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write((uint)0);
        writer.Write((uint)xorBytes);
        writer.Write(0);
        writer.Write(0);
        writer.Write((uint)0);
        writer.Write((uint)0);

        var rect = new Rectangle(0, 0, width, height);
        var bitmapData = bitmap.LockBits(
            rect,
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        var pixels = new byte[Math.Abs(bitmapData.Stride) * height];
        try
        {
            Marshal.Copy(bitmapData.Scan0, pixels, 0, pixels.Length);
        }
        finally
        {
            bitmap.UnlockBits(bitmapData);
        }

        var stride = Math.Abs(bitmapData.Stride);
        var rowBuffer = new byte[width * 4];
        for (var y = height - 1; y >= 0; y--)
        {
            Buffer.BlockCopy(pixels, y * stride, rowBuffer, 0, rowBuffer.Length);
            writer.Write(rowBuffer);
        }

        var maskRow = new byte[maskStride];
        for (var y = height - 1; y >= 0; y--)
        {
            Array.Clear(maskRow);
            var rowOffset = y * stride;
            for (var x = 0; x < width; x++)
            {
                if (pixels[rowOffset + x * 4 + 3] == 0)
                {
                    maskRow[x / 8] |= (byte)(0x80 >> (x % 8));
                }
            }

            writer.Write(maskRow);
        }
    }

    private CursorSchemeSnapshot CaptureCursorScheme() =>
        CaptureCursorScheme(SecureDesktopCursorValues, _session);

    private static CursorSchemeSnapshot CaptureCursorScheme(
        IReadOnlyCollection<string> valueNames,
        Guid? session,
        string registryPath = CursorRegistryPath)
    {
        using var cursorKey = Registry.CurrentUser.OpenSubKey(
            registryPath,
            writable: false)
            ?? throw new InvalidOperationException(
                "The Windows cursor registry key is unavailable.");
        var values = new Dictionary<
            string,
            CursorRegistryValue>(StringComparer.OrdinalIgnoreCase);
        var names = cursorKey.GetValueNames();
        foreach (var valueName in valueNames)
        {
            var exists = names.Contains(
                valueName,
                StringComparer.OrdinalIgnoreCase);
            values[valueName] = exists
                ? new CursorRegistryValue(
                    true,
                    cursorKey.GetValue(
                        valueName,
                        null,
                        RegistryValueOptions.DoNotExpandEnvironmentNames)
                        ?.ToString(),
                    (int)cursorKey.GetValueKind(valueName))
                : new CursorRegistryValue(false, null, null);
        }

        var snapshot = new CursorSchemeSnapshot(values, session);
        ValidateSnapshot(snapshot, valueNames);
        return snapshot;
    }

    private static void SaveCursorSchemeBackup(CursorSchemeSnapshot snapshot) =>
        SaveAtomic(BackupPath, snapshot);

    private static void SaveAtomic<T>(string path, T value, int maxBytes = int.MaxValue)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, BackupJsonOptions);
        if (bytes.Length > maxBytes)
            throw new InvalidOperationException("Cursor backup too large.");
        var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
        }
    }

    // Serialize a rapid restart with the old helper. Never consume a newer
    // session's backup. A legacy backup has no owner and is for startup only.
    internal static void RecoverOrphanedCursorScheme(Guid? session = null) =>
        WithRecoveryLock(() =>
        {
            // If rollback itself failed and the overlay resumed, unwind the
            // short-lived runtime override before the persistent transaction.
            RecoverRuntimeScheme(session);
            try { PersistentThemes.Recover(session); }
            catch (Exception ex) when (session is null && IsThemeError(ex))
            {
                // Preserve an unreadable receipt for repair without blocking
                // startup of the ordinary pointer and recovery guard.
                Debug.WriteLine(ex);
            }
        });

    private static void WithRecoveryLock(Action action)
    {
        using var gate = new Mutex(false, @"Local\MorphCursor.SchemeRecovery");
        try
        {
            if (!gate.WaitOne(TimeSpan.FromSeconds(5)))
                throw new IOException("Another cursor recovery is in progress.");
        }
        catch (AbandonedMutexException)
        {
            // The previous owner died while restoring. Reapply the backup.
        }

        try { action(); }
        finally { gate.ReleaseMutex(); }
    }

    private static void RecoverRuntimeScheme(Guid? session)
    {
        if (!File.Exists(BackupPath))
        {
            if (session is null) ReloadSystemScheme();
            return;
        }

        var snapshot = JsonSerializer.Deserialize<CursorSchemeSnapshot>(
            File.ReadAllText(BackupPath), BackupJsonOptions)
            ?? throw new InvalidOperationException("Invalid cursor scheme backup.");
        if (session.HasValue && snapshot.Session != session)
            return;

        RestoreCursorRegistry(snapshot);
        ReloadSystemScheme();
        File.Delete(BackupPath);
        TryDeleteSecureCursorFiles();
    }

    private void RestoreOriginalCursorScheme()
    {
        StopShellAnimation();
        if (_originalCursorScheme is null)
        {
            ReloadSystemScheme();
            _secureThemeKey = null;
            return;
        }

        RestoreCursorRegistry(_originalCursorScheme);
        ReloadSystemScheme();
        _originalCursorScheme = null;
        _secureThemeKey = null;
        if (File.Exists(BackupPath))
        {
            File.Delete(BackupPath);
        }

        TryDeleteSecureCursorFiles();
    }

    private static void ValidateSnapshot(CursorSchemeSnapshot snapshot) =>
        ValidateSnapshot(snapshot, SecureDesktopCursorValues);

    private static void ValidateSnapshot(
        CursorSchemeSnapshot snapshot,
        IReadOnlyCollection<string> valueNames)
    {
        if (snapshot.Values is null || valueNames.Any(name =>
                !snapshot.Values.TryGetValue(name, out var saved) || saved is null ||
                (saved.Exists && (saved.Value is null ||
                    saved.Kind is not (null or (int)RegistryValueKind.String or (int)RegistryValueKind.ExpandString)))))
            throw new InvalidOperationException("Incomplete or invalid cursor scheme backup.");
    }

    private static void RestoreCursorRegistry(CursorSchemeSnapshot snapshot) =>
        RestoreCursorRegistry(snapshot, SecureDesktopCursorValues);

    private static void RestoreCursorRegistry(
        CursorSchemeSnapshot snapshot,
        IReadOnlyCollection<string> valueNames,
        string registryPath = CursorRegistryPath)
    {
        ValidateSnapshot(snapshot, valueNames);
        using var cursorKey = Registry.CurrentUser.OpenSubKey(
            registryPath,
            writable: true)
            ?? throw new InvalidOperationException(
                "The Windows cursor registry key is unavailable.");
        foreach (var valueName in valueNames)
        {
            var value = snapshot.Values[valueName];
            if (!value.Exists)
            {
                cursorKey.DeleteValue(
                    valueName,
                    throwOnMissingValue: false);
                continue;
            }

            var kind = value.Kind is null
                ? RegistryValueKind.String
                : (RegistryValueKind)value.Kind.Value;
            cursorKey.SetValue(
                valueName,
                value.Value ?? string.Empty,
                kind);
        }
    }

    private static void TryDeleteSecureCursorFiles()
    {
        try
        {
            if (Directory.Exists(SecureCursorDirectory))
            {
                Directory.Delete(
                    SecureCursorDirectory,
                    recursive: true);
            }
        }
        catch (IOException)
        {
            // Windows may hold the just-restored cursor files briefly.
        }
        catch (UnauthorizedAccessException)
        {
            // Cleanup is best effort; the cursor scheme itself is restored.
        }
    }

    private static void Install(int cursorId, nint cursor)
    {
        if (NativeMethods.SetSystemCursor(cursor, (uint)cursorId))
        {
            return;
        }

        var error = new Win32Exception();
        NativeMethods.DestroyCursor(cursor);
        throw error;
    }

    // Resting pose of CursorSurface.DrawSpinningLine, on the 32-unit .cur canvas.
    private static void DrawBusyLine(
        Graphics graphics, NativeColors colors, double width, float x, float y, float halfLength, float phase)
    {
        using var outline = CreateRoundedPen(colors.Outline, (float)width + 2.4f);
        using var line = CreateRoundedPen(colors.Fill, (float)width);
        var (sin, cos) = MathF.SinCos(phase * MathF.PI / 180);
        var a = new PointF(x + sin * halfLength, y - cos * halfLength);
        var b = new PointF(x - sin * halfLength, y + cos * halfLength);
        graphics.DrawLine(outline, a, b);
        graphics.DrawLine(line, a, b);
    }

    private static void DrawBase(
        Graphics graphics,
        NativeColors colors,
        CursorBaseStyle style,
        double strokeWidth)
    {
        switch (style)
        {
            case CursorBaseStyle.Dot:
                using (var outline = new Pen(
                           colors.Outline,
                           (float)strokeWidth + 2.2f))
                using (var fill = new SolidBrush(colors.Fill))
                {
                    graphics.FillEllipse(fill, 12, 12, 8, 8);
                    graphics.DrawEllipse(outline, 12, 12, 8, 8);
                }
                break;
            case CursorBaseStyle.Chevron:
                using (var outline = CreateRoundedPen(
                           colors.Outline,
                           (float)strokeWidth + 2.8f))
                using (var line = CreateRoundedPen(
                           colors.Fill,
                           (float)strokeWidth))
                {
                    var points = new[]
                    {
                        new PointF(7, 17),
                        new PointF(2, 2),
                        new PointF(15, 11)
                    };
                    graphics.DrawLines(outline, points);
                    graphics.DrawLines(line, points);
                }
                break;
            case CursorBaseStyle.WindowsArrow:
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(
                    [
                        new PointF(1, 1),
                        new PointF(1, 22),
                        new PointF(6, 17),
                        new PointF(9, 24),
                        new PointF(13, 22),
                        new PointF(10, 15),
                        new PointF(19, 15)
                    ]);
                    FillOutlined(
                        graphics,
                        path,
                        colors,
                        (float)strokeWidth);
                }
                break;
            default:
                using (var path = new GraphicsPath())
                {
                    path.AddPolygon(
                    [
                        new PointF(2, 2),
                        new PointF(6, 19),
                        new PointF(10, 12),
                        new PointF(18, 11)
                    ]);
                    FillOutlined(
                        graphics,
                        path,
                        colors,
                        (float)strokeWidth);
                }
                break;
        }
    }

    private static void DrawLinkCursor(
        Graphics graphics,
        NativeColors colors,
        LinkCursorStyle linkStyle,
        double strokeWidth)
    {
        if (linkStyle == LinkCursorStyle.Hand)
        {
            DrawHand(graphics, colors, strokeWidth);
            return;
        }

        DrawCircle(graphics, colors, strokeWidth);
    }

    private static void DrawHand(
        Graphics graphics,
        NativeColors colors,
        double strokeWidth)
    {
        using var path = new GraphicsPath();
        path.AddLines(
        [
            new PointF(10.0f, 2.0f),
            new PointF(8.3f, 3.0f),
            new PointF(8.3f, 13.0f),
            new PointF(4.8f, 10.6f),
            new PointF(3.3f, 12.2f),
            new PointF(8.2f, 20.6f),
            new PointF(10.8f, 23.8f),
            new PointF(19.6f, 23.8f),
            new PointF(21.4f, 19.8f),
            new PointF(22.0f, 13.4f),
            new PointF(19.9f, 11.4f),
            new PointF(17.9f, 11.9f),
            new PointF(17.4f, 10.6f),
            new PointF(15.2f, 10.4f),
            new PointF(14.7f, 9.6f),
            new PointF(12.2f, 9.5f),
            new PointF(11.8f, 3.0f)
        ]);
        path.CloseFigure();
        FillOutlined(graphics, path, colors, (float)strokeWidth);
    }

    private static void DrawCircle(
        Graphics graphics,
        NativeColors colors,
        double strokeWidth)
    {
        using var outline = CreateRoundedPen(
            colors.Outline,
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            colors.Fill,
            (float)strokeWidth);
        graphics.DrawEllipse(outline, 8, 8, 16, 16);
        graphics.DrawEllipse(accentPen, 8, 8, 16, 16);
    }

    private static void DrawIBeam(
        Graphics graphics,
        NativeColors colors,
        double strokeWidth)
    {
        using var outline = CreateRoundedPen(
            colors.Outline,
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            colors.Fill,
            (float)strokeWidth);
        using var path = new GraphicsPath();
        path.StartFigure();
        path.AddLine(16, 6, 16, 26);
        path.StartFigure();
        path.AddLine(13.6f, 6, 18.4f, 6);
        path.StartFigure();
        path.AddLine(13.6f, 26, 18.4f, 26);
        graphics.DrawPath(outline, path);
        graphics.DrawPath(accentPen, path);
    }

    private static void DrawForbidden(
        Graphics graphics,
        NativeColors colors,
        double strokeWidth)
    {
        using var outline = CreateRoundedPen(
            colors.Outline,
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            colors.Fill,
            (float)strokeWidth);
        using var path = new GraphicsPath();
        path.AddEllipse(7, 7, 18, 18);
        path.StartFigure();
        path.AddLine(9.64f, 9.64f, 22.36f, 22.36f);
        graphics.DrawPath(outline, path);
        graphics.DrawPath(accentPen, path);
    }

    private static void DrawCrosshair(
        Graphics graphics,
        NativeColors colors,
        double strokeWidth)
    {
        using var outline = CreateRoundedPen(
            colors.Outline,
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            colors.Fill,
            (float)strokeWidth);
        using var path = new GraphicsPath();
        path.AddEllipse(12, 12, 8, 8);
        path.StartFigure();
        path.AddLine(6, 16, 12, 16);
        path.StartFigure();
        path.AddLine(20, 16, 26, 16);
        path.StartFigure();
        path.AddLine(16, 6, 16, 12);
        path.StartFigure();
        path.AddLine(16, 20, 16, 26);
        graphics.DrawPath(outline, path);
        graphics.DrawPath(accentPen, path);
    }

    private static void DrawHelp(
        Graphics graphics,
        NativeColors colors,
        CursorBaseStyle style,
        double strokeWidth)
    {
        DrawBase(graphics, colors, style, strokeWidth);
        using var outline = CreateRoundedPen(
            colors.Outline,
            (float)strokeWidth + 2.6f);
        using var accentPen = CreateRoundedPen(
            colors.Fill,
            (float)strokeWidth);
        using var dotBrush = new SolidBrush(colors.Fill);
        using var dotOutline = new SolidBrush(colors.Outline);

        graphics.DrawArc(outline, 19, 3, 7, 7, 195, 245);
        graphics.DrawLine(outline, 22.5f, 10, 22.5f, 12.5f);
        graphics.DrawArc(accentPen, 19, 3, 7, 7, 195, 245);
        graphics.DrawLine(accentPen, 22.5f, 10, 22.5f, 12.5f);
        graphics.FillEllipse(dotOutline, 20.6f, 14.3f, 3.8f, 3.8f);
        graphics.FillEllipse(dotBrush, 21.3f, 15.0f, 2.4f, 2.4f);
    }

    private static void DrawResize(
        Graphics graphics,
        NativeColors colors,
        double strokeWidth,
        float angle)
    {
        var state = graphics.Save();
        graphics.TranslateTransform(16, 16);
        graphics.RotateTransform(angle);
        graphics.TranslateTransform(-16, -16);
        using var outline = CreateRoundedPen(
            colors.Outline,
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            colors.Fill,
            (float)strokeWidth);
        foreach (var pen in new[] { outline, accentPen })
        {
            graphics.DrawLine(pen, 6, 16, 26, 16);
            graphics.DrawLine(pen, 6, 16, 10, 13);
            graphics.DrawLine(pen, 6, 16, 10, 19);
            graphics.DrawLine(pen, 26, 16, 22, 13);
            graphics.DrawLine(pen, 26, 16, 22, 19);
        }
        graphics.Restore(state);
    }

    private static void DrawMove(
        Graphics graphics,
        NativeColors colors,
        double strokeWidth)
    {
        using var outline = CreateRoundedPen(
            colors.Outline,
            (float)strokeWidth + 2.8f);
        using var accentPen = CreateRoundedPen(
            colors.Fill,
            (float)strokeWidth);
        using var path = new GraphicsPath();
        // 水平双向箭头
        path.StartFigure();
        path.AddLine(6, 16, 26, 16);
        path.StartFigure();
        path.AddLines([new PointF(10, 13), new PointF(6, 16), new PointF(10, 19)]);
        path.StartFigure();
        path.AddLines([new PointF(22, 13), new PointF(26, 16), new PointF(22, 19)]);
        // 垂直双向箭头
        path.StartFigure();
        path.AddLine(16, 6, 16, 26);
        path.StartFigure();
        path.AddLines([new PointF(13, 10), new PointF(16, 6), new PointF(19, 10)]);
        path.StartFigure();
        path.AddLines([new PointF(13, 22), new PointF(16, 26), new PointF(19, 22)]);
        graphics.DrawPath(outline, path);
        graphics.DrawPath(accentPen, path);
    }

    private static void FillOutlined(
        Graphics graphics,
        GraphicsPath path,
        NativeColors colors,
        float strokeWidth)
    {
        using var outline = new Pen(
            colors.Outline,
            strokeWidth + 1.8f)
        {
            LineJoin = LineJoin.Round
        };
        using var fill = new SolidBrush(colors.Fill);
        graphics.DrawPath(outline, path);
        graphics.FillPath(fill, path);
    }

    private static Pen CreateRoundedPen(Color color, float width) =>
        new(color, width)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round
        };

    private readonly record struct NativeColors(Color Fill, Color Outline, int MinimumSide = 0)
    {
        public static NativeColors From(CursorSettings settings)
        {
            var colors = CursorColors.Resolve(settings);
            return new(ParseColor(colors.Fill), ParseColor(colors.Outline));
        }
    }

    private static Color ParseColor(string value)
    {
        if (value.Length == 9 && value[0] == '#')
        {
            return Color.FromArgb(
                Convert.ToByte(value.Substring(1, 2), 16),
                Convert.ToByte(value.Substring(3, 2), 16),
                Convert.ToByte(value.Substring(5, 2), 16),
                Convert.ToByte(value.Substring(7, 2), 16));
        }

        return ColorTranslator.FromHtml(value);
    }

    private static void ReloadSystemScheme()
    {
        if (!NativeMethods.SystemParametersInfo(
                NativeMethods.SpiSetCursors,
                0,
                nint.Zero,
                0))
        {
            throw new Win32Exception(
                "Unable to restore the Windows cursor scheme.");
        }
    }

    private readonly record struct ThemeKey(
        CursorPreset Preset,
        CursorBaseStyle BaseStyle,
        LinkCursorStyle LinkStyle,
        CursorColors Colors,
        double StrokeWidth,
        double CursorSize,
        CursorSizes ShapeSizes,
        uint SystemDpi,
        int MinimumSide);

    internal readonly record struct SecureThemeKey(
        CursorBaseStyle BaseStyle,
        LinkCursorStyle LinkStyle,
        CursorColors Colors,
        double StrokeWidth,
        int ArrowSize,
        int LinkSize,
        int TextSize,
        int MinimumSide);

    internal sealed record CursorSchemeSnapshot(
        Dictionary<string, CursorRegistryValue> Values, Guid? Session = null);

    internal sealed record CursorRegistryValue(
        bool Exists,
        string? Value,
        int? Kind);

    private enum SystemCursorMode
    {
        Original,
        Hidden,
        ShellTheme
    }
}

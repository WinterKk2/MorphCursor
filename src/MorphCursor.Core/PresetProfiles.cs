namespace MorphCursor.Core;

public sealed class PresetProfiles
{
    private readonly Dictionary<CursorPreset, CursorSettings> _profiles = [];

    public PresetProfiles(
        CursorSettings activeSettings,
        IReadOnlyDictionary<CursorPreset, CursorSettings>? savedProfiles = null)
    {
        foreach (var preset in Enum.GetValues<CursorPreset>())
        {
            var settings =
                savedProfiles is not null &&
                savedProfiles.TryGetValue(preset, out var saved)
                    ? saved with { Preset = preset }
                    : PresetCatalog.Create(preset);
            _profiles[preset] = settings.Normalize();
        }

        Remember(activeSettings);
    }

    public void Remember(CursorSettings settings)
    {
        var normalized = settings.Normalize();
        _profiles[normalized.Preset] = normalized;
    }

    public CursorSettings Get(
        CursorPreset preset,
        CursorSettings globalSource)
    {
        var settings = _profiles.TryGetValue(preset, out var saved)
            ? saved
            : PresetCatalog.Create(preset);
        return ApplyGlobalSettings(
            settings with { Preset = preset },
            globalSource);
    }

    public CursorSettings Reset(
        CursorPreset preset,
        CursorSettings globalSource)
    {
        var settings = ApplyGlobalSettings(
            PresetCatalog.Create(preset),
            globalSource);
        Remember(settings);
        return settings;
    }

    public IReadOnlyDictionary<CursorPreset, CursorSettings> Snapshot() =>
        new Dictionary<CursorPreset, CursorSettings>(_profiles);

    public static CursorSettings ApplyGlobalSettings(
        CursorSettings settings,
        CursorSettings globalSource) =>
        settings with
        {
            LowPowerMode = globalSource.LowPowerMode,
            CompatibilityMode = globalSource.CompatibilityMode,
            ExcludedApps = globalSource.ExcludedApps,
            KeyEffect = globalSource.KeyEffect,
            KeycapSize = globalSource.KeycapSize,
            KeyGlyphSize = globalSource.KeyGlyphSize,
            WheelPullEnabled = globalSource.WheelPullEnabled,
            KeyPulseEnabled = globalSource.KeyPulseEnabled,
            ShowKeyLetters = globalSource.ShowKeyLetters && globalSource.KeyPulseEnabled,
            HideNativeCursor = globalSource.HideNativeCursor,
            ShellCursorFallback = globalSource.ShellCursorFallback,
            ShellCursorAnimation = globalSource.ShellCursorAnimation,
            PauseInFullscreen = globalSource.PauseInFullscreen,
            ClickAnchorSnap = globalSource.ClickAnchorSnap,
            FinderEnabled = globalSource.FinderEnabled,
            FinderZoom = globalSource.FinderZoom,
            FinderStars = globalSource.FinderStars,
            FinderElasticity = globalSource.FinderElasticity,
            AutoStart = globalSource.AutoStart,
            ShowTrayIcon = globalSource.ShowTrayIcon,
            ShowDiagnostics = globalSource.ShowDiagnostics
        };
}

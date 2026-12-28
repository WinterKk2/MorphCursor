using System.IO;
using System.Text.Json;
using MorphCursor.Core;

namespace MorphCursor.App.Configuration;

internal sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly string _bundledSettingsPath;

    public SettingsStore()
        : this(
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "MorphCursor",
                "settings.json"),
            Path.Combine(AppContext.BaseDirectory, "settings.json"))
    {
    }

    internal SettingsStore(
        string userSettingsPath,
        string bundledSettingsPath)
    {
        UserSettingsPath = Path.GetFullPath(userSettingsPath);
        PresetProfilesPath = Path.Combine(
            Path.GetDirectoryName(UserSettingsPath)
            ?? throw new InvalidOperationException(
                "The settings path has no parent directory."),
            "preset-profiles.json");
        _bundledSettingsPath = Path.GetFullPath(bundledSettingsPath);
    }

    public string UserSettingsPath { get; }

    public string PresetProfilesPath { get; }

    public CursorSettings Load()
    {
        if (TryLoad(UserSettingsPath, out var userSettings))
        {
            return userSettings;
        }

        return TryLoad(_bundledSettingsPath, out var bundledSettings)
            ? bundledSettings
            : PresetCatalog.Create(CursorPreset.VibeMinimal);
    }

    public void Save(CursorSettings settings)
    {
        var directory = Path.GetDirectoryName(UserSettingsPath)
            ?? throw new InvalidOperationException(
                "The settings path has no parent directory.");
        Directory.CreateDirectory(directory);

        var temporaryPath = UserSettingsPath + ".tmp";
        File.WriteAllText(
            temporaryPath,
            JsonSerializer.Serialize(settings.Normalize(), Options));
        File.Move(temporaryPath, UserSettingsPath, overwrite: true);
    }

    public IReadOnlyDictionary<CursorPreset, CursorSettings> LoadProfiles()
    {
        if (!File.Exists(PresetProfilesPath))
        {
            return new Dictionary<CursorPreset, CursorSettings>();
        }

        try
        {
            var profiles =
                JsonSerializer.Deserialize<
                    Dictionary<CursorPreset, CursorSettings>>(
                    File.ReadAllText(PresetProfilesPath),
                    Options)
                ?? [];
            // A null entry must not prevent the remaining presets from loading.
            return profiles.Where(pair => pair.Value is not null).ToDictionary(
                pair => pair.Key,
                pair => (pair.Value with
                {
                    Preset = pair.Key
                }).Normalize());
        }
        catch (JsonException)
        {
            return new Dictionary<CursorPreset, CursorSettings>();
        }
        catch (IOException)
        {
            return new Dictionary<CursorPreset, CursorSettings>();
        }
        catch (UnauthorizedAccessException)
        {
            return new Dictionary<CursorPreset, CursorSettings>();
        }
    }

    public void SaveProfiles(
        IReadOnlyDictionary<CursorPreset, CursorSettings> profiles)
    {
        var directory = Path.GetDirectoryName(PresetProfilesPath)
            ?? throw new InvalidOperationException(
                "The preset profiles path has no parent directory.");
        Directory.CreateDirectory(directory);

        var normalized = profiles.ToDictionary(
            pair => pair.Key,
            pair => (pair.Value with
            {
                Preset = pair.Key
            }).Normalize());
        var temporaryPath = PresetProfilesPath + ".tmp";
        File.WriteAllText(
            temporaryPath,
            JsonSerializer.Serialize(normalized, Options));
        File.Move(temporaryPath, PresetProfilesPath, overwrite: true);
    }

    private static bool TryLoad(
        string path,
        out CursorSettings settings)
    {
        settings = PresetCatalog.Create(CursorPreset.VibeMinimal);
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            var json = File.ReadAllText(path);
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return false;
            var hasStrokeWidth = document.RootElement
                .EnumerateObject()
                .Any(property => property.Name.Equals(
                    "strokeWidth",
                    StringComparison.OrdinalIgnoreCase));
            var hasAnimationRevision = document.RootElement
                .EnumerateObject()
                .Any(property => property.Name.Equals(
                    "animationRevision",
                    StringComparison.OrdinalIgnoreCase));
            settings = JsonSerializer.Deserialize<CursorSettings>(
                           json,
                           Options)
                       ?? settings;
            if (!hasStrokeWidth)
            {
                settings = settings with
                {
                    RefreshRate = 144,
                    StrokeWidth = 2.0,
                    GlowStrength = 0
                };
            }
            if (!hasAnimationRevision)
            {
                settings = settings with
                {
                    AnimationRevision = 2,
                    TransitionSpeed = Math.Min(
                        settings.TransitionSpeed,
                        12)
                };
            }

            settings = settings.Normalize();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}

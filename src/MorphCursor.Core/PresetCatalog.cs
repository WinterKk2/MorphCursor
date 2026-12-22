namespace MorphCursor.Core;

public static class PresetCatalog
{
    public static CursorSettings Create(CursorPreset preset) => preset switch
    {
        CursorPreset.NeonTrail => new CursorSettings
        {
            Preset = CursorPreset.NeonTrail,
            BaseStyle = CursorBaseStyle.CutArrow,
            AccentColor = "#B1A4CE",
            RefreshRate = 144,
            FollowFrequency = 20,
            DampingRatio = 0.86,
            CursorSize = 0.72,
            RightClickColor = "#E3BC77",
            StrokeWidth = 2.0,
            TransitionSpeed = 8,
            VelocityStretchStrength = 0.24,
            InertiaSpeed = 11,
            ClickPulseDuration = 0.34,
            ClickPulseSize = 26,
            GlowStrength = 0
        },
        CursorPreset.SoftDot => new CursorSettings
        {
            Preset = CursorPreset.SoftDot,
            BaseStyle = CursorBaseStyle.Dot,
            AccentColor = "#FFF8EC",
            RefreshRate = 144,
            FollowFrequency = 18,
            DampingRatio = 1.0,
            CursorSize = 0.94,
            RightClickColor = "#DA9176",
            StrokeWidth = 1.8,
            TransitionSpeed = 8,
            VelocityStretchStrength = 0.12,
            InertiaSpeed = 9,
            ClickPulseDuration = 0.38,
            ClickPulseSize = 20,
            GlowStrength = 0
        },
        CursorPreset.WindowsClassic => new CursorSettings
        {
            Preset = CursorPreset.WindowsClassic,
            BaseStyle = CursorBaseStyle.WindowsArrow,
            AccentColor = "#FFFFFF",
            RefreshRate = 144,
            FollowFrequency = 24,
            DampingRatio = 0.92,
            CursorSize = 0.92,
            RightClickColor = "#8FAEC8",
            StrokeWidth = 1.4,
            TransitionSpeed = 9,
            VelocityStretchStrength = 0.16,
            InertiaSpeed = 15,
            ClickPulseDuration = 0.28,
            ClickPulseSize = 22,
            GlowStrength = 0
        },
        _ => new CursorSettings
        {
            Preset = CursorPreset.VibeMinimal,
            BaseStyle = CursorBaseStyle.Chevron,
            AccentColor = "#92B4A0",
            RefreshRate = 144,
            FollowFrequency = 24,
            DampingRatio = 0.94,
            CursorSize = 0.74,
            RightClickColor = "#DA9176",
            StrokeWidth = 2.0,
            TransitionSpeed = 9,
            VelocityStretchStrength = 0.22,
            InertiaSpeed = 12,
            ClickPulseDuration = 0.28,
            ClickPulseSize = 22,
            GlowStrength = 0
        }
    };
}

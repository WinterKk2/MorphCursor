namespace MorphCursor.Core;

public sealed record CursorSettings
{
    public UiLanguage Language { get; init; } = UiLanguage.Chinese;

    public CursorPreset Preset { get; init; } = CursorPreset.VibeMinimal;

    public CursorBaseStyle BaseStyle { get; init; } = CursorBaseStyle.Chevron;

    public int RefreshRate { get; init; } = 144;

    public bool LowPowerMode { get; init; }
    public bool CompatibilityMode { get; init; }
    public string ExcludedApps { get; init; } = "";

    [System.Text.Json.Serialization.JsonIgnore]
    public int EffectiveRefreshRate => Math.Clamp(RefreshRate, 30, LowPowerMode || CompatibilityMode ? 60 : 240);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool EffectivePauseInFullscreen => PauseInFullscreen && !CompatibilityMode;

    public double FollowFrequency { get; init; } = FollowProfile.Balanced.Frequency;

    public double DampingRatio { get; init; } = FollowProfile.Balanced.Damping;

    public double CursorSize { get; init; } = 1.0;

    public CursorSizes ShapeSizes { get; init; } = CursorSizes.Empty;

    public double SizeFor(CursorState state) => ShapeSizes[state] ?? CursorSize;

    public bool WheelPullEnabled { get; init; } = true;

    public bool KeyPulseEnabled { get; init; }
    public KeyboardEffect KeyEffect { get; init; }
    public KeyboardHoldMode KeyHoldMode { get; init; } = KeyboardHoldMode.Charge;
    public int KeyRepeatRate { get; init; } = 10;
    public double KeycapSize { get; init; } = 1;
    public double KeyGlyphSize { get; init; } = 1;

    // Global local preference. Keyboard effects themselves remain opt-in.
    public bool ShowKeyLetters { get; init; } = true;

    // Persist one scatter style independently of its display preference.
    [System.Text.Json.Serialization.JsonIgnore]
    public KeyboardEffect EffectiveKeyEffect => KeyEffect == KeyboardEffect.Keycap ? KeyboardEffect.Keycap :
        KeyPulseEnabled && ShowKeyLetters ? KeyboardEffect.KeyGlyph : KeyboardEffect.Symbols;

    public string AccentColor { get; init; } = "#70F6D2";

    public string OutlineColor { get; init; } = CursorColors.DefaultOutline;

    public CursorColorMode ColorMode { get; init; }

    public string RightClickColor { get; init; } = "#FF987A";

    public double StrokeWidth { get; init; } = 2.0;

    public LinkCursorStyle LinkStyle { get; init; } = LinkCursorStyle.Circle;

    public ButtonAnimation LeftButtonAnimation { get; init; } = ButtonAnimation.Primary;

    public ButtonAnimation MiddleButtonAnimation { get; init; } = ButtonAnimation.Squeeze;

    public ButtonAnimation RightButtonAnimation { get; init; } = ButtonAnimation.Secondary;

    public const double FinderHoldUntilMoved = -1;

    public bool HideNativeCursor { get; init; } = true;

    public bool ExcludeFromCapture { get; init; } = true;

    public bool ShellCursorFallback { get; init; } = true;

    public bool ShellCursorAnimation { get; init; } = true;

    public bool PauseInFullscreen { get; init; } = true;

    public bool ClickAnchorSnap { get; init; } = true;

    public bool FinderEnabled { get; init; } = true;

    public int FinderZoom { get; init; } = 7;

    public double FinderHoldSeconds { get; init; } = 0.3;

    public bool FinderStars { get; init; } = true;

    public int FinderElasticity { get; init; } = 2;

    public bool AutoStart { get; init; }

    public bool ShowTrayIcon { get; init; } = true;

    public int AnimationRevision { get; init; } = 3;

    public double TransitionSpeed { get; init; } = 14;

    public double VelocityStretchStrength { get; init; } = 0.28;

    public double InertiaSpeed { get; init; } = 12;

    public double ReleaseBounceEnergy { get; init; } = 1;

    public double ClickPulseDuration { get; init; } = 0.42;

    public double ClickPulseSize { get; init; } = 32;

    public double GlowStrength { get; init; }

    public bool ShowDiagnostics { get; init; }

    public CursorSettings Normalize() => Normalize(FollowProfile.FromFrequency(FollowFrequency));

    private CursorSettings Normalize(FollowProfile motion) => this with
    {
        Language = Enum.IsDefined(Language) ? Language : UiLanguage.Chinese,
        ExcludedApps = (ExcludedApps is { Length: > 512 } ? ExcludedApps[..512] : ExcludedApps ?? "").Trim(),
        KeyEffect = KeyEffect is KeyboardEffect.Symbols or KeyboardEffect.KeyGlyph
            ? KeyboardEffect.Symbols : KeyboardEffect.Keycap,
        KeyHoldMode = Enum.IsDefined(KeyHoldMode) ? KeyHoldMode : KeyboardHoldMode.Charge,
        KeyRepeatRate = Math.Clamp(KeyRepeatRate, 2, 24),
        KeycapSize = double.IsFinite(KeycapSize) ? Math.Clamp(KeycapSize, .5, 2) : 1,
        KeyGlyphSize = double.IsFinite(KeyGlyphSize) ? Math.Clamp(KeyGlyphSize, .5, 2) : 1,
        LinkStyle = Enum.IsDefined(LinkStyle)
            ? LinkStyle
            : LinkCursorStyle.Circle,
        LeftButtonAnimation = Enum.IsDefined(LeftButtonAnimation) ? LeftButtonAnimation : ButtonAnimation.Primary,
        MiddleButtonAnimation = Enum.IsDefined(MiddleButtonAnimation) ? MiddleButtonAnimation : ButtonAnimation.Squeeze,
        RightButtonAnimation = Enum.IsDefined(RightButtonAnimation) ? RightButtonAnimation : ButtonAnimation.Secondary,
        AnimationRevision = Math.Max(AnimationRevision, 3),
        FinderZoom = Math.Clamp(FinderZoom, 2, 7),
        FinderHoldSeconds = double.IsFinite(FinderHoldSeconds)
            ? (FinderHoldSeconds < 0 ? FinderHoldUntilMoved : Math.Clamp(FinderHoldSeconds, 0.3, 10))
            : 0.3,
        FinderElasticity = Math.Clamp(FinderElasticity, 1, 3),
        RefreshRate = Math.Clamp(RefreshRate, 30, 240),
        FollowFrequency = motion.Frequency,
        DampingRatio = motion.Damping,
        CursorSize = Math.Clamp(
            Preset == CursorPreset.SoftDot
            && AnimationRevision < 3
            && Math.Abs(CursorSize - 0.78) < 0.0001
                ? 0.94
                : double.IsFinite(CursorSize) ? CursorSize : 1,
            0.5,
            3.0),
        ShapeSizes = ShapeSizes?.Normalize() ?? CursorSizes.Empty,
        TransitionSpeed = Math.Clamp(TransitionSpeed, 1, 30),
        VelocityStretchStrength = Math.Clamp(VelocityStretchStrength, 0, 5.0),
        InertiaSpeed = Math.Clamp(InertiaSpeed, 1, 30),
        ReleaseBounceEnergy = double.IsFinite(ReleaseBounceEnergy)
            ? Math.Clamp(ReleaseBounceEnergy, 0, 4)
            : 1,
        ClickPulseDuration = Math.Clamp(ClickPulseDuration, 0.1, 1.2),
        ClickPulseSize = Math.Clamp(ClickPulseSize, 10, 64),
        GlowStrength = Math.Clamp(GlowStrength, 0, 2),
        StrokeWidth = Math.Clamp(StrokeWidth, 0.8, 4.0),
        AccentColor = IsHexColor(AccentColor) ? AccentColor : "#70F6D2",
        OutlineColor = IsHexColor(OutlineColor) && !CursorColors.BothTransparent(AccentColor, OutlineColor)
            ? OutlineColor : CursorColors.DefaultOutline,
        ColorMode = Enum.IsDefined(ColorMode) ? ColorMode : CursorColorMode.Original,
        RightClickColor = IsHexColor(RightClickColor)
            ? RightClickColor
            : "#FF987A"
    };

    public static bool IsHexColor(string? value)
    {
        if (value is null || value.Length is not (7 or 9) || value[0] != '#')
        {
            return false;
        }

        return value.AsSpan(1).IndexOfAnyExcept(
            "0123456789abcdefABCDEF".AsSpan()) < 0;
    }
}

using System.Numerics;

namespace MorphCursor.Core;

// Sampled in physical screen pixels at key-down. Zero scale is reserved
// for the stationary settings preview and off-screen local rendering.
public readonly record struct KeyOrigin(Vector2 Center, float Scale, bool Native = false);

// A label or a live particle field. No translated text is collected.
public readonly record struct KeycapFrame(byte Code, float Age = 0, bool Left = false, bool Below = false)
{
    public KeyBurst? Burst { get; init; }
    public KeycapSet? Caps { get; init; }
    public Vector2 Target { get; init; }
    internal int HoldId { get; init; }
    public bool Held => HoldId != 0;
    public float Depression { get; init; }
    public float PressTime { get; init; }
    internal float Headroom { get; init; }
    public const float MaxLift = 78;
    public const float PressPose = .18f;
    internal static float ChargeAt(float time) =>
        Math.Max(0, (time - PressPose) / (InputFeedback.FullCharge - PressPose));
    public float Charge => ChargeAt(PressTime);
    // Accelerating charge curve: controlled for short holds (<0.5s) and ramps up
    // rapidly so a ~1.5-2s hold launches cleanly to the top of the screen.
    public float PeakLift => Math.Min(Headroom, MaxLift * (0.75f * Charge + 3.2f * Charge * Charge * Charge));
    public float Lift
    {
        get
        {
            if (Held || Charge == 0) return 0;
            // Ballistic arc. The release pose and the landing both have
            // zero extra displacement, and the apex is halfway in time.
            var t = Math.Clamp((Age - PressPose) / (Lifetime - PressPose), 0, 1);
            return 4 * t * (1 - t) * PeakLift;
        }
    }
    public KeyOrigin Source { get; init; }
    public bool HasNative => Caps?.HasNative ?? Burst?.HasNative ?? Source.Native;
    public int Revision { get; init; }
    public const byte Mask = 0xff;
    public const float Lifetime = .44f;
    public bool Visible => Burst != null || (Code != 0 && Age >= 0 && Age < Lifetime);
    public bool HasPrintable
    {
        get
        {
            if (Caps != null)
            {
                foreach (var cap in Caps.Items)
                    if (IsPrintable(cap.Code)) return true;
                return false;
            }
            if (Burst == null) return IsPrintable(Code);
            foreach (var item in Burst.Items)
                if (IsPrintable(item.Code)) return true;
            return false;
        }
    }
    // Empty/overrun and reserved menu-mask VKs do not represent physical keys.
    public static bool IsKey(int vk) => vk is > 0 and < 0xff and not (0x07 or 0xe8);

    public static bool IsPrintable(int vk) => vk is >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5a
        or >= 0x60 and <= 0x69;

    public static byte Select(int vk, bool showLetters) => vk switch
    {
        0x08 or 0x09 or 0x0d or 0x10 or 0x11 or 0x12 or 0x14 or 0x1b or 0x20
            or >= 0x21 and <= 0x28 or 0x2d or 0x2e or 0x5b or >= 0x70 and <= 0x87 => (byte)vk,
        0x5c => 0x5b,
        0xa0 or 0xa1 => 0x10,
        0xa2 or 0xa3 => 0x11,
        0xa4 or 0xa5 => 0x12,
        >= 0x60 and <= 0x69 when showLetters => (byte)(vk - 0x30),
        _ when showLetters && IsPrintable(vk) => (byte)vk,
        _ => Mask
    };

    public string Label => Code switch
    {
        0x08 => "⌫", 0x09 => "Tab", 0x0d => "Enter", 0x10 => "Shift",
        0x11 => "Ctrl", 0x12 => "Alt", 0x14 => "Caps", 0x1b => "Esc", 0x20 => "Space",
        0x21 => "PgUp", 0x22 => "PgDn", 0x23 => "End", 0x24 => "Home",
        0x25 => "←", 0x26 => "↑", 0x27 => "→", 0x28 => "↓", 0x2d => "Ins",
        0x2e => "Del", 0x5b => "Win",
        >= 0x70 and <= 0x87 => $"F{Code - 0x6f}",
        >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5a => ((char)Code).ToString(),
        _ => ""
    };
}

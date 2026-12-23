namespace MorphCursor.Core;

/// <summary>The saved frequency also identifies the profile in v1 themes.</summary>
public readonly record struct FollowProfile(double Frequency, double Damping)
{
    public static readonly FollowProfile Soft = new(18, 1.00);
    public static readonly FollowProfile Balanced = new(24, 0.86);
    public static readonly FollowProfile Responsive = new(28, 0.94);

    // Map old sliders to the closest supported pair. Ties favor the middle setting.
    public static FollowProfile FromFrequency(double frequency) =>
        !double.IsFinite(frequency) ? Balanced :
        frequency < 21 ? Soft :
        frequency > 26 ? Responsive : Balanced;
}

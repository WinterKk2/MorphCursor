namespace MorphCursor.Core;

public readonly record struct CursorSnapshot(
    double ScreenX,
    double ScreenY,
    CursorState State,
    bool IsVisible,
    bool IsLeftButtonDown,
    bool IsRightButtonDown,
    nint Handle,
    bool IsMiddleButtonDown = false)
{
    public double WheelPull { get; init; }
    public KeycapFrame Keycap { get; init; }
}

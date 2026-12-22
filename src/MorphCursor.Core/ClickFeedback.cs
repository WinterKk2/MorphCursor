namespace MorphCursor.Core;

/// <summary>Button colour and signed displacement along each pressed shape's own path.</summary>
public sealed class ClickFeedback
{
    private ButtonMotion _left;
    private ButtonMotion _right;
    private ButtonMotion _middle;

    // Left, Middle and Right refer to the original animations, independent
    // of the physical buttons that now drive them.
    // Paint fades only once. Geometry can cross neutral several times.
    public double Left => _left.Opacity;
    public double Right => _right.Opacity;
    public double Middle => _middle.Opacity;
    public double LeftDeformation => _left.Displacement;
    public double RightDeformation => _right.Displacement;
    // Opposing buttons share a signed angle. Bound it to one full-energy
    // swing even if one side is still held as the other springs past neutral.
    private CursorBaseStyle? _arrowStyle;
    public double ArrowDeflection => _arrowStyle == CursorBaseStyle.CutArrow
        ? Math.Clamp(RightDeformation - LeftDeformation, -1.5, 1.5)
        : RightDeformation;
    public double ArrowCompression =>
        _arrowStyle is CursorBaseStyle.CutArrow or CursorBaseStyle.WindowsArrow ? 0 : LeftDeformation;
    // Keep the classic arrow silhouette clear while leaving room for overshoot.
    public double WindowsWingFold =>
        _arrowStyle == CursorBaseStyle.WindowsArrow ? 0.5 * LeftDeformation : 0;

    // The two corners are distinct even when their opposing rotations cancel.
    public (double Left, double Right) CutCornerOffsets =>
        (_arrowStyle == CursorBaseStyle.CutArrow ? 1.4 * LeftDeformation : 0, 1.4 * RightDeformation);
    public double MiddleScale => 1 - 0.18 * _middle.Displacement;
    public bool IsAnimating => _left.Moving || _right.Moving || _middle.Moving;

    public void Reset()
    {
        _left = _right = _middle = default;
        _arrowStyle = null;
    }

    public void OnShapeChanged()
    {
        // A released wing should not turn into a twisting hand when crossing a link.
        _left.CancelRelease();
        _right.CancelRelease();
        _middle.CancelRelease();
    }

    public void Step(bool left, bool right, bool middle, double delta,
        CursorSettings settings, CursorState state = CursorState.Arrow)
    {
        // Frequencies in Hz. Short wings and radial compression return more
        // quickly than a twist around an anchored tip.
        var (leftHz, rightHz) = state switch
        {
            CursorState.Link when settings.LinkStyle == LinkCursorStyle.Hand => (5.0, 4.5),
            CursorState.Link => (6.5, 6.5),
            CursorState.Arrow or CursorState.Unknown => settings.BaseStyle switch
            {
                CursorBaseStyle.Chevron => (6.25, 6.25),
                CursorBaseStyle.Dot => (6.75, 6.75),
                CursorBaseStyle.CutArrow => (4.5, 4.5),
                CursorBaseStyle.WindowsArrow => (6.25, 4.5),
                _ => (5.5, 4.5)
            },
            _ => (5.5, 5.5)
        };
        _arrowStyle = state is CursorState.Arrow or CursorState.Unknown ? settings.BaseStyle : null;
        var energy = settings.ReleaseBounceEnergy;
        // Shared motions release only after the last assigned button is up.
        bool Held(ButtonAnimation animation) =>
            (left && settings.LeftButtonAnimation == animation) ||
            (middle && settings.MiddleButtonAnimation == animation) ||
            (right && settings.RightButtonAnimation == animation);

        _left.Step(Held(ButtonAnimation.Primary), delta, energy, leftHz,
            _arrowStyle == CursorBaseStyle.CutArrow ? 36 : 42);
        _right.Step(Held(ButtonAnimation.Secondary), delta, energy, rightHz, 36);
        _middle.Step(Held(ButtonAnimation.Squeeze), delta, energy, 5.25, 0);
    }

    private struct ButtonMotion
    {
        private bool _down;
        private double _initial;
        private double _amplitude;
        private double _elapsed;
        public double Opacity { get; private set; }
        public double Displacement { get; private set; }
        public bool Moving { get; private set; }

        public void CancelRelease()
        {
            if (!_down)
                this = default;
        }

        public void Step(bool down, double dt, double energy, double hz, double attack)
        {
            if (!Moving && _down == down)
                return;

            if (down)
            {
                // Re-grab the moving part at its current position, without stacking impulses.
                _down = true;
                Opacity = Press(Opacity, dt, attack);
                Displacement = Press(Displacement, dt, attack);
                Moving = Opacity != 1 || Displacement != 1;
                return;
            }

            if (_down)
            {
                _down = false;
                _elapsed = 0;
                _initial = Displacement;
                // Energy is proportional to the square of the actual compression.
                // An interrupted return already beyond neutral stores no new compression.
                _amplitude = Math.Max(0, _initial) * Math.Sqrt(energy);
            }

            _elapsed += dt;
            Opacity *= Math.Exp(-32 * dt);
            if (Opacity < 0.002)
                Opacity = 0;

            // The base stroke returns smoothly even at zero energy. The damped
            // oscillator goes past neutral in the opposite direction. Its envelope
            // halves every half-period, independent of the render frame rate.
            double t = Math.Min(1, _elapsed / 0.035);
            double restore = _initial * (1 - t * t * (3 - 2 * t));
            double cycles = hz * _elapsed;
            double envelope = _amplitude * Math.Pow(0.5, 2 * cycles);
            if (energy <= 0 || envelope < 0.005)
                envelope = _amplitude = 0;

            Displacement = restore - envelope * Math.Sin(2 * Math.PI * cycles);
            Moving = t < 1 || Opacity > 0 || envelope > 0;
        }

        private static double Press(double current, double dt, double attack)
        {
            // Whole-pointer squeeze uses an 80 ms ease-out.
            if (attack == 0)
            {
                double remaining = Math.Max(0, Math.Sqrt(1 - current) - dt / 0.080);
                return 1 - remaining * remaining;
            }
            double amount = 1 - (1 - current) * Math.Exp(-attack * dt);
            return amount > 0.998 ? 1 : amount;
        }
    }
}

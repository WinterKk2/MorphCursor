using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MorphCursor.Core;
using Brush = System.Windows.Media.Brush;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using ColorConverter = System.Windows.Media.ColorConverter;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace MorphCursor.App.Rendering;

internal sealed class CursorSurface : FrameworkElement
{
    private static readonly Typeface DiagnosticTypeface = new("Segoe UI");
    private const double Sqrt2Over2 = 0.7071067811865476;
    private static readonly Point[] UnitCircle = BuildUnitCircle();

    private static Point[] BuildUnitCircle()
    {
        var points = new Point[36];
        for (var i = 0; i < points.Length; i++)
        {
            var angle = i * (Math.PI * 2 / points.Length);
            points[i] = new Point(Math.Cos(angle), Math.Sin(angle));
        }
        return points;
    }

    // 食指指尖精确锚定在热点 (0, 0)，其余控制点构成流畅圆润的极简指向手轮廓。
    private static readonly (double X, double Y)[] HandBaseControlPoints =
    [
        (0.0, 0.0),
        (-1.6, 1.0),
        (-1.6, 11.0),
        (-5.4, 8.6),
        (-6.9, 10.3),
        (-2.0, 18.8),
        (0.8, 21.8),
        (9.4, 21.8),
        (11.3, 17.6),
        (11.9, 11.2),
        (9.8, 9.2),
        (7.9, 9.8),
        (7.4, 8.4),
        (5.2, 8.2),
        (4.7, 7.4),
        (2.0, 7.3),
        (1.6, 1.0)
    ];

    private CursorSettings _settings = new();
    private Point _position;
    private CursorState _state = CursorState.Arrow;
    private CursorState _previousState = CursorState.Arrow;
    private Vector2 _velocity;
    private readonly VisualInertia _visualInertia = new();
    private Vector2 _inertiaAmount;
    private Vector2 _activeDragOffset;
    private VisualInertia.RadialTransform _radial;
    private bool _radialReady;
    private double _transitionProgress = 1;
    private double _sizeFrom = 1, _sizeTo = 1, _sizeProgress = 1;
    private (double Wheel, KeycapFrame Key) _feedback, _drawnFeedback;
    private readonly KeycapRenderer _keycap = new();
    private ScaleTransform? _feedbackScale;
    private RotateTransform? _pressRotation;
    private readonly ClickFeedback _click = new();
    private double _forbiddenShakeRemaining;
    private double _stateFoldAmount;
    private double _animationSeconds;
    private FinderFrame _finder = FinderFrame.Rest;
    private readonly FinderStars _stars = new();
    private static readonly Geometry StarShape = Freeze(Geometry.Parse(
        "M0,-1 Q.10,-1 .32,-.36 L.91,-.29 Q1.05,-.25 .92,-.11 L.49,.29 L.60,.86 Q.61,1 .45,.92 L0,.65 L-.45,.92 Q-.61,1 -.60,.86 L-.49,.29 L-.92,-.11 Q-1.05,-.25 -.91,-.29 L-.32,-.36 Q-.10,-1 0,-1 Z"));
    private static readonly Geometry GlintShape = Freeze(Geometry.Parse(
        "M0,-1 C.15,-.26 .18,-.18 .85,0 C.18,.18 .15,.26 0,1 C-.15,.26 -.18,.18 -.85,0 C-.18,-.18 -.15,-.26 0,-1 Z"));
    private static readonly Brush StarGold = Freeze(new LinearGradientBrush(
        Color.FromRgb(255,246,143), Color.FromRgb(255,175,54), 90));
    private static readonly Brush StarCream = Freeze(new SolidColorBrush(Color.FromRgb(255,252,221)));
    private static readonly Pen StarEdge = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(220,143,84,23)), .135)
        { LineJoin = PenLineJoin.Round });
    private static readonly Pen StarHalo = Freeze(new Pen(new SolidColorBrush(Color.FromArgb(180,255,253,221)), .36)
        { LineJoin = PenLineJoin.Round });

    // The off-screen software renderer repeatedly tessellates each star's
    // halo and gradient. Rasterize the three tiny styles once at 2x resolution.
    // Desktop drawing remains vector-based at the monitor's own resolution.
    private static class StarSprites
    {
        // Pushing opacity groups creates a full intermediate layer per star.
        // An image brush blends directly into the destination instead.
        internal static readonly ImageBrush[,] Brushes = CreateBrushes();

        private static ImageBrush[,] CreateBrushes()
        {
            var brushes = new ImageBrush[3, 32];
            for (int i = 0; i < 3; i++)
            {
                var sprite = Create(i);
                for (int j = 0; j < 32; j++)
                    brushes[i, j] = Freeze(new ImageBrush(sprite) { Opacity = j / 31d });
            }
            return brushes;
        }

        private static BitmapSource Create(int style)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.PushTransform(new MatrixTransform(24, 0, 0, 24, 30, 30));
                DrawStar(dc, style);
                dc.Pop();
            }
            var image = new RenderTargetBitmap(60, 60, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            return Freeze(image);
        }
    }

    private static void DrawStar(DrawingContext dc, int style)
    {
        var shape = style == 0 ? StarShape : GlintShape;
        dc.DrawGeometry(null, StarHalo, shape);
        dc.DrawGeometry(style == 1 ? StarCream : StarGold, StarEdge, shape);
    }

    internal bool HasStars => !_stars.Visible.IsEmpty;

    internal void DrawStars(DrawingContext dc, double before = double.PositiveInfinity,
        double after = double.PositiveInfinity)
    {
        foreach (var star in _stars.Visible)
        {
            var transform = Matrix.Identity;
            transform.Scale(star.Radius,star.Radius);
            transform.Rotate(star.Angle);
            // The native cursor has a finite bitmap. Keep the glints inside
            // it independently of the pointer, so they cannot change its zoom.
            var margin = star.Radius * 1.5 + 2;
            double Fit(double x) => Math.Clamp(x, Math.Min(0, margin - before), Math.Max(0, after - margin));
            transform.Translate(_position.X + Fit(star.Offset.X), _position.Y + Fit(star.Offset.Y));
            dc.PushTransform(new MatrixTransform(transform));
            if (double.IsFinite(before))
            {
                var alpha = Math.Clamp((int)Math.Round(star.Opacity * 31), 0, 31);
                dc.DrawRectangle(StarSprites.Brushes[star.Style, alpha], null, new Rect(-1.25, -1.25, 2.5, 2.5));
            }
            else
            {
                dc.PushOpacity(star.Opacity);
                DrawStar(dc, star.Style);
                dc.Pop();
            }
            dc.Pop();
        }
    }

    internal void CancelFinder()
    {
        SetFinder(FinderFrame.Rest);
        _visualInertia.Reset();
        _inertiaAmount = _activeDragOffset = Vector2.Zero;
    }

    internal void SetFinder(FinderFrame frame)
    {
        if (!frame.Active) _stars.Reset();
        _finder = frame;
    }

    private bool _isVisible;
    private ScaleTransform? _normalScale;
    private bool _simpleFrame;
    private Vector2 _lastDrawnInertia;
    private double _lastDrawnTilt;
    private (bool Left, bool Right, bool Middle) _lastDrawnButtons;
    // Retain only the last outline for each symbol. Rotation is applied
    // separately, so a change of angle does not require new line segments.
    private (Point Position, double Top, double Bottom, double Width) _beamKey;
    private StreamGeometry? _beamGeometry;
    private (Point Center, double HalfLength) _spinnerKey;
    private StreamGeometry? _spinnerGeometry;
    internal bool FrameChanged { get; private set; }
    private double _framesPerSecond;
    private double _updateMilliseconds;

    private Color _accent = Color.FromRgb(0x70, 0xF6, 0xD2);
    private Color _rightClick = Color.FromRgb(0xFF, 0x98, 0x7A);
    private Brush _accentBrush = Brushes.Aquamarine;
    private Brush _opaqueAccentBrush = Brushes.Aquamarine;
    private Brush _leftPressGradientBrush = Brushes.Aquamarine;
    private Brush _rightPressGradientBrush = Brushes.Coral;
    private Brush _middlePressBrush = Brushes.White;
    private Brush _diagnosticTextBrush = Brushes.White;
    private Brush _diagnosticBackgroundBrush = Brushes.Black;
    private Pen _accentPen = new(Brushes.Aquamarine, 2.2);
    private Pen _opaqueAccentPen = new(Brushes.Aquamarine, 2.2);
    private Pen _leftPressGradientPen = new(Brushes.Aquamarine, 2.2);
    private Pen _rightPressGradientPen = new(Brushes.Coral, 2.2);
    private Pen _middlePressPen = new(Brushes.White, 2.2);
    private Pen _outlinePen = new(Brushes.Black, 4);
    private Pen? _glowPen;

    internal double LeftPressAmount => _click.Left;

    internal double RightPressAmount => _click.Right;

    internal double MiddlePressAmount => _click.Middle;

    internal double TransitionProgress => _transitionProgress;

    // Absolute theme scale before click, input feedback and finder zoom.
    internal double VisibleSize { get; private set; } = 1;
    internal bool IsSizeTransitioning => _sizeProgress < 1;
    internal bool FeedbackChanged => _feedback != _drawnFeedback;

    internal void SetFeedback(double wheelPull, KeycapFrame key)
    {
        if (_feedback.Key.Visible && !key.Visible) _keycap.Clear();
        // During the readable hold the key face is identical. A held key
        // should not keep invalidating WPF or rewriting the native cursor.
        if (key.Burst == null && key.Age is >= .115f and <= .275f) key = key with { Age = .12f };
        _feedback = (double.IsFinite(wheelPull) ? Math.Clamp(wheelPull, -1, 1) : 0,
            key.Visible ? key : default);
    }

    private void SnapSize(CursorState state)
    {
        VisibleSize = _sizeFrom = _sizeTo = _settings.SizeFor(state);
        _sizeProgress = 1;
    }

    private void UpdateSize(CursorState state, double delta)
    {
        var target = _settings.SizeFor(state);
        if (target != _sizeTo)
        {
            // A third shape or a quick reversal starts at the currently
            // visible size. A resize glyph may switch instantly while its
            // size continues to blend independently of the glyph transition.
            _sizeFrom = VisibleSize;
            _sizeTo = target;
            _sizeProgress = _sizeFrom == _sizeTo ? 1 : 0;
        }
        else if (IsSizeTransitioning)
        {
            _sizeProgress = Math.Min(1, _sizeProgress + delta * _settings.TransitionSpeed);
            VisibleSize = IsSizeTransitioning
                ? Lerp(_sizeFrom, _sizeTo, SmoothStep(_sizeProgress))
                : _sizeTo;
        }
    }

    internal CursorState CurrentState => _state;

    internal CursorState PreviousState => _previousState;

    internal bool IsAnimating =>
        _finder.Active
        || IsSizeTransitioning || FeedbackChanged
        || _transitionProgress < 0.999
        || !_visualInertia.IsSettled()
        || _click.IsAnimating
        || _forbiddenShakeRemaining > 0.001
        || _state is CursorState.Wait or CursorState.AppStarting;

    public void Configure(CursorSettings settings)
    {
        ApplySettings(settings);
    }

    public void ApplySettings(CursorSettings settings)
    {
        if (_settings.LeftButtonAnimation != settings.LeftButtonAnimation ||
            _settings.MiddleButtonAnimation != settings.MiddleButtonAnimation ||
            _settings.RightButtonAnimation != settings.RightButtonAnimation)
            _click.Reset();
        else if (_settings.BaseStyle != settings.BaseStyle ||
                 (_state == CursorState.Link && _settings.LinkStyle != settings.LinkStyle))
            _click.OnShapeChanged();
        _simpleFrame = false;
        _settings = settings.Normalize();
        if (!_isVisible || _settings.SizeFor(_state) != _sizeTo)
            SnapSize(_state);
        if (_settings.LeftButtonAnimation == ButtonAnimation.None)
            _forbiddenShakeRemaining = 0;
        var colors = CursorColors.Resolve(_settings);
        _accent = (Color)ColorConverter.ConvertFromString(colors.Fill);
        _rightClick = (Color)ColorConverter.ConvertFromString(
            _settings.RightClickColor);
        BuildResources((Color)ColorConverter.ConvertFromString(colors.Outline));

        InvalidateVisual();
    }

    public void SetVisible(bool visible)
    {
        if (_isVisible == visible)
        {
            return;
        }

        _simpleFrame = false;
        _isVisible = visible;
        if (!visible)
        {
            SetFinder(FinderFrame.Rest);
            _feedback = _drawnFeedback = default;
            _keycap.Clear();
            SnapSize(_state);
            _visualInertia.Reset();
            _inertiaAmount = Vector2.Zero;
            _activeDragOffset = Vector2.Zero;
            _forbiddenShakeRemaining = 0;
            _click.Reset();
        }

        InvalidateVisual();
    }

    public void SetDiagnostics(bool visible)
    {
        ApplySettings(_settings with { ShowDiagnostics = visible });
    }

    public void TriggerForbiddenFeedback()
    {
        if (_settings.LeftButtonAnimation != ButtonAnimation.None)
            _forbiddenShakeRemaining = 0.18;
    }

    public void UpdateCursor(
        Point position,
        CursorState state,
        bool leftPressed,
        bool rightPressed,
        double deltaSeconds,
        Vector2 velocity,
        double framesPerSecond,
        double updateMilliseconds) =>
        UpdateCursor(
            position,
            state,
            leftPressed,
            rightPressed,
            middlePressed: false,
            deltaSeconds,
            velocity,
            framesPerSecond,
            updateMilliseconds);

    public void UpdateCursor(
        Point position,
        CursorState state,
        bool leftPressed,
        bool rightPressed,
        bool middlePressed,
        double deltaSeconds,
        Vector2 velocity,
        double framesPerSecond,
        double updateMilliseconds)
    {
        var delta = Math.Clamp(deltaSeconds, 0, 0.05);
        var samePose = _simpleFrame && _position == position && state == _state;
        _position = position;
        if (state != _state || IsSizeTransitioning)
            UpdateSize(state, delta);
        if (_finder.Active)
            _stars.Step(_finder, deltaSeconds, VisibleSize,
                state == CursorState.Arrow && _settings.BaseStyle != CursorBaseStyle.Dot);
        _velocity = velocity;
        _inertiaAmount = _visualInertia.Step(
            velocity,
            (float)delta,
            _settings.InertiaSpeed);
        _activeDragOffset = _settings.VelocityStretchStrength > 0.001
            ? VisualInertia.ResolveAnchoredDrag(
                _inertiaAmount,
                _settings.VelocityStretchStrength)
            : Vector2.Zero;
        _framesPerSecond = framesPerSecond;
        _updateMilliseconds = updateMilliseconds;
        _isVisible = true;
        _animationSeconds += delta;

        bool shapeChanged = state != _state;
        if (shapeChanged)
        {
            // Window hit testing can expose a resize cursor for only a narrow
            // border band. Showing the old arrow while that state is settling
            // makes Excel's top edge feel delayed. Resize cursors are already
            // complete geometric shapes, so switch them atomically and leave
            // the elastic motion to the pointer position itself.
            if (IsResizeState(state) || IsResizeState(_state))
            {
                _previousState = _state = state;
                _transitionProgress = 1;
            }
            // 若在过渡尚未完成时折返原状态（如快速扫过链接又移出），从当前进度无缝反转收回，避免折半跳帧。
            else if (state == _previousState && _transitionProgress < 1)
            {
                (_previousState, _state) = (_state, state);
                _transitionProgress = Math.Clamp(1.0 - _transitionProgress, 0, 1);
            }
            else
            {
                _previousState = _transitionProgress < 0.5
                    ? _previousState
                    : _state;
                _state = state;
                _transitionProgress = 0;
            }
        }
        else
        {
            _transitionProgress = Math.Min(
                1,
                _transitionProgress + delta * _settings.TransitionSpeed);
        }

        _click.Step(leftPressed, rightPressed, middlePressed, delta, _settings, _state);
        if (shapeChanged)
        {
            // Account for a release and a hover change arriving in the same snapshot.
            _click.OnShapeChanged();
        }

        if (_forbiddenShakeRemaining > 0)
        {
            _forbiddenShakeRemaining = Math.Max(0, _forbiddenShakeRemaining - delta);
        }

        // Windows moves the window (or HCURSOR) separately. Once a steady
        // glide produces the same shape, keep its pixels. Compare against the
        // last drawn pose, not the previous sample, so tiny changes accumulate.
        _simpleFrame = state is not (CursorState.Wait or CursorState.AppStarting) &&
            !_settings.ShowDiagnostics && !_finder.Active && _transitionProgress >= 1 &&
            !IsSizeTransitioning && !_click.IsAnimating && _forbiddenShakeRemaining <= 0;
        var buttons = (leftPressed, rightPressed, middlePressed);
        var pose = _settings.VelocityStretchStrength <= 0.001 ? Vector2.Zero : _inertiaAmount;
        // The I-beam responds only to horizontal tilt. Vertical movement,
        // the dead zone and the capped tilt do not change its pixels.
        var tilt = state == CursorState.Text ? TextTilt() : 0;
        var changed = state switch
        {
            CursorState.Text => _lastDrawnTilt != tilt,
            CursorState.Arrow or CursorState.Link when !leftPressed && !rightPressed && !middlePressed =>
                Vector2.DistanceSquared(_lastDrawnInertia, pose) > 0.00000025f ||
                (_lastDrawnInertia.LengthSquared() < 0.000001f) != (pose.LengthSquared() < 0.000001f),
            _ => _lastDrawnInertia != pose
        };
        FrameChanged = !samePose || !_simpleFrame || FeedbackChanged || _lastDrawnButtons != buttons || changed;
        if (!FrameChanged) return;
        _drawnFeedback = _feedback;
        _lastDrawnInertia = pose;
        _lastDrawnTilt = tilt;
        _lastDrawnButtons = buttons;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        RenderContent(drawingContext);
    }

    // A new native slot starts with its own shape, never a half-completed
    // transition that belonged to the previous slot.
    internal void ResetNativeFrame(CursorState state)
    {
        SetVisible(false);
        _previousState = _state = state;
        SnapSize(state);
        _transitionProgress = 1;
    }

    internal Color BurstColor => _accent;
    internal Point KeycapAnchor => _position;

    internal Point BurstCenter
    {
        get
        {
            var (cx, cy) = KeyboardLayout.Center(_settings, _state);
            return Lerp(_position, DeformTipPoint(Offset(cx, cy)), VisibleSize);
        }
    }

    internal void RenderContent(DrawingContext drawingContext, bool includeStars = true, double keycapScale = 1,
        KeyboardViewport viewport = default)
    {
        if (_settings.ShowDiagnostics)
        {
            DrawDiagnostics(drawingContext);
        }

        if (!_isVisible)
        {
            return;
        }

        _radialReady = false;
        // The pointer occludes the first few pixels, just like finder stars.
        // This keeps the click tip and the body clean during rapid typing.
        if (!_finder.Active && _feedback.Key.Burst != null && keycapScale > 0)
        {
            _keycap.DrawBurst(drawingContext, _feedback.Key, BurstCenter, keycapScale,
                _settings.KeyGlyphSize, _accent, 1, viewport);
        }
        if (_finder.Active)
        {
            if (includeStars) DrawStars(drawingContext);
            var tip = HasInsetTip ? VisibleSize : 0;
            var transform = Matrix.Identity;
            transform.Translate(-tip, -tip);
            transform.ScaleAt(_finder.Scale, _finder.Scale, _position.X, _position.Y);
            drawingContext.PushTransform(new MatrixTransform(transform));
        }

        // Keep stars, diagnostics and the window position out of the impulse.
        var feedback = _feedback.Wheel != 0;
        if (feedback)
            drawingContext.PushTransform(FeedbackTransform());

        var hasShake = _forbiddenShakeRemaining > 0.001 && _state == CursorState.Forbidden;
        if (hasShake)
        {
            var elapsed = 0.18 - _forbiddenShakeRemaining;
            var decay = _forbiddenShakeRemaining / 0.18;
            var shakeX = Math.Sin(elapsed * Math.PI * 24) * 2.2 * decay;
            drawingContext.PushTransform(new TranslateTransform(shakeX, 0));
        }

        var arrowRotation = _settings.BaseStyle switch
        {
            CursorBaseStyle.CutArrow
                or CursorBaseStyle.AdaptiveArrow
                or CursorBaseStyle.WindowsArrow when
                _state is CursorState.Arrow or CursorState.Unknown =>
                _click.ArrowDeflection * 6,
            _ => 0
        };
        if (Math.Abs(arrowRotation) > 0.01)
        {
            // The cut arrow's drawn tip is one local unit in from the hotspot.
            // Rotate around that same tip after the inner size transform.
            var pivot = _settings.BaseStyle == CursorBaseStyle.CutArrow
                ? Lerp(_position, DeformTipPoint(Offset(1, 1)), VisibleSize * _click.MiddleScale)
                : _position;
            drawingContext.PushTransform(PressRotation(arrowRotation, pivot));
        }

        // Squeeze scales the whole pointer. On arrows and hands the other
        // two animations move the local contour or rotate it.
        var pressScale = _click.MiddleScale;
        bool shapeHandlesPress = _state switch
        {
            CursorState.Arrow or CursorState.Unknown => _settings.BaseStyle != CursorBaseStyle.Dot,
            CursorState.Link => _settings.LinkStyle == LinkCursorStyle.Hand,
            _ => false
        };
        if (!shapeHandlesPress)
        {
            // These states also compress or widen the entire symbol for the primary/secondary animations.
            pressScale *= (1 - _click.LeftDeformation * (_settings.BaseStyle == CursorBaseStyle.Chevron ? 0.12 : 0.08))
                * (1 + _click.RightDeformation * (_settings.BaseStyle == CursorBaseStyle.Dot ? 0.05 : 0.04));
        }
        var transition = SmoothStep(_transitionProgress);

        if (_transitionProgress < 1)
        {
            if (!TryDrawSemanticTransition(
                    drawingContext,
                    _previousState,
                    _state,
                    transition,
                    pressScale))
            {
                var firstHalf = transition < 0.5;
                DrawTransitionState(
                    drawingContext,
                    firstHalf ? _previousState : _state,
                    scale: pressScale,
                    foldAmount: firstHalf
                        ? SmoothStep(transition * 2)
                        : SmoothStep((1 - transition) * 2));
            }
        }
        else
        {
            DrawTransitionState(
                drawingContext,
                _state,
                scale: pressScale);
        }

        if (Math.Abs(arrowRotation) > 0.01)
        {
            drawingContext.Pop();
        }

        if (hasShake)
        {
            drawingContext.Pop();
        }
        if (feedback)
            drawingContext.Pop();
        if (_finder.Active)
            drawingContext.Pop();
        else if (_feedback.Key.Visible && _feedback.Key.Burst == null && keycapScale > 0)
        {
            if (viewport.PixelsPerDip > 0 && _feedback.Key.Source.Scale > 0)
                _keycap.DrawLocated(drawingContext, _feedback.Key, viewport, _settings.KeycapSize, _accent, nativeOnly: true);
            else DrawKeycap(drawingContext, _position, keycapScale);
        }
    }

    internal void DrawKeycap(DrawingContext dc, Point at, double scale, double burstDistance = 1)
    {
        if (_feedback.Key.Burst != null)
            _keycap.DrawBurst(dc, _feedback.Key, at, scale, _settings.KeyGlyphSize, _accent, burstDistance);
        else
            _keycap.Draw(dc, _feedback.Key, at, scale * _settings.KeycapSize, _accent);
    }

    private RotateTransform PressRotation(double angle, Point pivot)
    {
        if (_pressRotation == null || _pressRotation.Angle != angle ||
            _pressRotation.CenterX != pivot.X || _pressRotation.CenterY != pivot.Y)
            _pressRotation = Freeze(new RotateTransform(angle, pivot.X, pivot.Y));
        return _pressRotation;
    }

    private ScaleTransform FeedbackTransform()
    {
        var wheel = _feedback.Wheel;
        var centered = _state switch
        {
            CursorState.Link => _settings.LinkStyle == LinkCursorStyle.Circle,
            CursorState.Text or CursorState.Crosshair or CursorState.Forbidden or CursorState.Move => true,
            CursorState.Wait => false,
            _ => IsResizeState(_state) || _settings.BaseStyle == CursorBaseStyle.Dot
        };
        // Pull the tail relative to the same tip used for click rotation.
        var pivot = HasInsetTip
            ? Lerp(_position, DeformTipPoint(Offset(1, 1)), VisibleSize * _click.MiddleScale)
            : _position;
        var sx = 1 - 0.045 * Math.Abs(wheel);
        var sy = 1 + (centered ? 0.055 * Math.Abs(wheel) : 0.17 * wheel);
        if (_feedbackScale == null || _feedbackScale.ScaleX != sx || _feedbackScale.ScaleY != sy ||
            _feedbackScale.CenterX != pivot.X || _feedbackScale.CenterY != pivot.Y)
            _feedbackScale = Freeze(new ScaleTransform(sx, sy, pivot.X, pivot.Y));
        return _feedbackScale;
    }

    // A symmetric zoom cannot distinguish the two wheel directions on a
    // centered shape. Stretch the leading half and let the other half yield.
    private double PullFromCenter(double y) =>
        y + _feedback.Wheel * Math.Abs(y) * 0.16;

    private void DrawTransitionState(
        DrawingContext context,
        CursorState state,
        double scale,
        double foldAmount = 0)
    {
        PushStateScale(context, scale);
        _stateFoldAmount = foldAmount;
        DrawState(context, state);
        _stateFoldAmount = 0;
        context.Pop();
    }

    private void PushStateScale(DrawingContext context, double scale)
    {
        if (scale == 1)
        {
            if (_normalScale == null || _normalScale.ScaleX != VisibleSize ||
                _normalScale.CenterX != _position.X || _normalScale.CenterY != _position.Y)
                _normalScale = Freeze(new ScaleTransform(VisibleSize, VisibleSize,
                    _position.X, _position.Y));
            context.PushTransform(_normalScale);
        }
        else
        {
            context.PushTransform(new ScaleTransform(VisibleSize * scale, VisibleSize * scale,
                _position.X, _position.Y));
        }
    }

    private bool TryDrawSemanticTransition(
        DrawingContext context,
        CursorState from,
        CursorState to,
        double progress,
        double scale)
    {
        PushStateScale(context, scale);
        var handled = true;
        if (IsArrowState(from) && to == CursorState.Link)
        {
            DrawArrowLinkMorph(context, progress);
        }
        else if (from == CursorState.Link && IsArrowState(to))
        {
            DrawArrowLinkMorph(context, 1 - progress);
        }
        else if (from == CursorState.Link && to == CursorState.Text)
        {
            DrawLinkTextMorph(context, progress);
        }
        else if (from == CursorState.Text && to == CursorState.Link)
        {
            DrawLinkTextMorph(context, 1 - progress);
        }
        else if (IsArrowState(from) && to == CursorState.Crosshair)
        {
            DrawArrowRadialMorph(
                context,
                progress,
                CursorState.Crosshair);
        }
        else if (from == CursorState.Crosshair && IsArrowState(to))
        {
            DrawArrowRadialMorph(
                context,
                1 - progress,
                CursorState.Crosshair);
        }
        else if (IsArrowState(from) && to == CursorState.Forbidden)
        {
            DrawArrowRadialMorph(
                context,
                progress,
                CursorState.Forbidden);
        }
        else if (from == CursorState.Forbidden && IsArrowState(to))
        {
            DrawArrowRadialMorph(
                context,
                1 - progress,
                CursorState.Forbidden);
        }
        else if (from == CursorState.Link &&
                 to == CursorState.Crosshair)
        {
            DrawLinkCrosshairMorph(context, progress);
        }
        else if (from == CursorState.Crosshair &&
                 to == CursorState.Link)
        {
            DrawLinkCrosshairMorph(context, 1 - progress);
        }
        else if (from == CursorState.Link &&
                 to == CursorState.Forbidden)
        {
            DrawLinkForbiddenMorph(context, progress);
        }
        else if (from == CursorState.Forbidden &&
                 to == CursorState.Link)
        {
            DrawLinkForbiddenMorph(context, 1 - progress);
        }
        else if (from == CursorState.Crosshair &&
                 to == CursorState.Forbidden)
        {
            DrawCrosshairForbiddenMorph(context, progress);
        }
        else if (from == CursorState.Forbidden &&
                 to == CursorState.Crosshair)
        {
            DrawCrosshairForbiddenMorph(context, 1 - progress);
        }
        else if (IsArrowState(from) &&
                 to == CursorState.AppStarting)
        {
            DrawArrowAppStartingMorph(context, progress);
        }
        else if (from == CursorState.AppStarting &&
                 IsArrowState(to))
        {
            DrawArrowAppStartingMorph(context, 1 - progress);
        }
        else if (IsArrowState(from) &&
                 to == CursorState.Help)
        {
            DrawArrowHelpMorph(context, progress);
        }
        else if (from == CursorState.Help &&
                 IsArrowState(to))
        {
            DrawArrowHelpMorph(context, 1 - progress);
        }
        else if (from == CursorState.Wait &&
                 to == CursorState.AppStarting)
        {
            DrawWaitAppStartingMorph(context, progress);
        }
        else if (from == CursorState.AppStarting &&
                 to == CursorState.Wait)
        {
            DrawWaitAppStartingMorph(context, 1 - progress);
        }
        else if (TryGetResizeAngle(from, out var fromAngle) &&
                 TryGetResizeAngle(to, out var toAngle))
        {
            DrawResize(
                context,
                LerpAngle(fromAngle, toAngle, progress));
        }
        else
        {
            handled = false;
        }

        context.Pop();
        return handled;
    }

    private void DrawArrowLinkMorph(
        DrawingContext context,
        double linkAmount)
    {
        linkAmount = SmoothStep(linkAmount);
        if (_settings.LinkStyle == LinkCursorStyle.Hand)
        {
            DrawArrowHandMorph(context, linkAmount);
            return;
        }

        if (_settings.BaseStyle == CursorBaseStyle.Dot)
        {
            var radius = Lerp(4, 8, linkAmount);
            var ringGeometry = new StreamGeometry();
            using (var shape = ringGeometry.Open())
            {
                AppendStretchedEllipseFigure(shape, radius, radius);
            }
            ringGeometry.Freeze();
            DrawLayeredStrokeGeometry(context, ringGeometry);
            var fillRadius = 4 * (1 - linkAmount);
            if (fillRadius > 0.01)
            {
                context.DrawEllipse(
                    _accentBrush,
                    null,
                    _position,
                    fillRadius,
                    fillRadius);
            }
            return;
        }

        if (_settings.BaseStyle == CursorBaseStyle.Chevron)
        {
            DrawChevronLinkMorph(context, linkAmount);
            return;
        }

        ReadOnlySpan<Point> arrowPoints = _settings.BaseStyle == CursorBaseStyle.WindowsArrow
            ? stackalloc Point[]
            {
                Offset(0, 0),
                Offset(0.5, 20),
                Offset(5, 15),
                Offset(8, 22),
                Offset(12, 20),
                Offset(9, 13),
                Offset(17, 13)
            }
            : stackalloc Point[]
            {
                Offset(1, 1),
                Offset(5, 18),
                Offset(9, 11),
                Offset(17, 10)
            };
        DrawFilledArrowLinkMorph(context, arrowPoints, linkAmount);
    }

    private void DrawArrowHandMorph(
        DrawingContext context,
        double handAmount)
    {
        const int samples = 48;
        Span<Point> handPoints = stackalloc Point[HandContourLength];
        BuildHandContourPoints(handPoints, leftPress: 0, rightPress: 0);
        Span<Point> handSamples = stackalloc Point[samples];
        ResamplePolygon(handPoints, handSamples);
        Span<Point> morphPoints = stackalloc Point[samples];

        if (_settings.BaseStyle == CursorBaseStyle.Chevron)
        {
            // V 形双翼先靠拢、向下舒展为手型轮廓，同时内部实心连续填满。
            ReadOnlySpan<Point> chevronSpine = stackalloc Point[]
            {
                Offset(1, 1),
                Offset(6, 16),
                Offset(10, 13),
                Offset(14, 10)
            };
            ResamplePolygon(chevronSpine, morphPoints);
            for (var index = 0; index < samples; index++)
            {
                morphPoints[index] = Lerp(DeformTipPoint(morphPoints[index]), handSamples[index], handAmount);
            }

            var geometry = CreatePolylineGeometry(morphPoints, isFilled: true, isClosed: true);
            DrawGlow(context, geometry);
            context.DrawGeometry(null, _outlinePen, geometry);
            var fillScale = SmoothStep(Math.Clamp((handAmount - 0.12) / 0.88, 0, 1));
            if (fillScale > 0.01)
            {
                context.PushOpacity(fillScale);
                context.DrawGeometry(_accentBrush, null, geometry);
                context.Pop();
            }

            if (handAmount < 0.99)
            {
                context.PushOpacity(1 - handAmount);
                context.DrawGeometry(null, _accentPen, geometry);
                context.Pop();
            }
            return;
        }

        if (_settings.BaseStyle == CursorBaseStyle.Dot)
        {
            const int dotSamples = 24;
            Span<Point> dotPoints = stackalloc Point[dotSamples];
            for (var index = 0; index < dotSamples; index++)
            {
                var angle = -Math.PI / 2 + index * (Math.PI * 2 / dotSamples);
                dotPoints[index] = DeformRadialPoint(Offset(
                    Math.Cos(angle) * 4.2,
                    Math.Sin(angle) * 4.2));
            }
            ResamplePolygon(dotPoints, morphPoints);
        }
        else
        {
            ReadOnlySpan<Point> basePolygon = _settings.BaseStyle == CursorBaseStyle.WindowsArrow
                ? stackalloc Point[]
                {
                    DeformTipPoint(Offset(0, 0)),
                    DeformTipPoint(Offset(0.5, 20)),
                    DeformTipPoint(Offset(5, 15)),
                    DeformTipPoint(Offset(8, 22)),
                    DeformTipPoint(Offset(12, 20)),
                    DeformTipPoint(Offset(9, 13)),
                    DeformTipPoint(Offset(17, 13))
                }
                : stackalloc Point[]
                {
                    DeformTipPoint(Offset(1, 1)),
                    DeformTipPoint(Offset(5, 18)),
                    DeformTipPoint(Offset(9, 11)),
                    DeformTipPoint(Offset(17, 10))
                };
            ResamplePolygon(basePolygon, morphPoints);
        }
        for (var index = 0; index < samples; index++)
        {
            morphPoints[index] = Lerp(morphPoints[index], handSamples[index], handAmount);
        }

        var morphed = CreatePolylineGeometry(morphPoints, isFilled: true, isClosed: true);
        DrawGlow(context, morphed);
        context.DrawGeometry(null, _outlinePen, morphed);
        context.DrawGeometry(_accentBrush, null, morphed);
    }

    private void DrawChevronLinkMorph(
        DrawingContext context,
        double linkAmount)
    {
        const int samples = 40;
        Span<Point> points = stackalloc Point[samples + 1];
        var arcAmount = SmoothStep(Math.Clamp(linkAmount / 0.55, 0, 1));
        var closeAmount = SmoothStep(Math.Clamp(
            (linkAmount - 0.55) / 0.45,
            0,
            1));
        var sweep = Lerp(242, 360, closeAmount);
        var start = 149 - (sweep - 242) * 0.5;
        var left = DeformTipPoint(Offset(6, 16));
        var tip = DeformTipPoint(Offset(1, 1));
        var right = DeformTipPoint(Offset(14, 10));

        for (var index = 0; index <= samples; index++)
        {
            var amount = index / (double)samples;
            var chevronPoint = amount <= 0.5
                ? Lerp(left, tip, amount * 2)
                : Lerp(tip, right, (amount - 0.5) * 2);
            var angle = (start + sweep * amount) * Math.PI / 180;
            var arcPoint = DeformRadialPoint(Offset(
                Math.Cos(angle) * 8,
                Math.Sin(angle) * 8));
            points[index] = Lerp(
                chevronPoint,
                arcPoint,
                arcAmount);
        }

        var geometry = CreatePolylineGeometry(
            points,
            isFilled: false,
            isClosed: false);
        DrawLayeredStrokeGeometry(context, geometry);
    }

    private void DrawFilledArrowLinkMorph(
        DrawingContext context,
        ReadOnlySpan<Point> arrowPoints,
        double linkAmount)
    {
        const int samples = 48;
        Span<Point> outlinePoints = stackalloc Point[samples];
        ResamplePolygon(arrowPoints, outlinePoints);
        var firstOffset = arrowPoints[0] - _position;
        var startAngle = Math.Atan2(firstOffset.Y, firstOffset.X);
        for (var index = 0; index < samples; index++)
        {
            var amount = index / (double)samples;
            var arrowPoint = DeformTipPoint(outlinePoints[index]);
            var angle = startAngle + amount * Math.PI * 2;
            var circlePoint = DeformRadialPoint(Offset(
                Math.Cos(angle) * 8,
                Math.Sin(angle) * 8));
            outlinePoints[index] = Lerp(
                arrowPoint,
                circlePoint,
                linkAmount);
        }

        var outline = CreatePolylineGeometry(
            outlinePoints,
            isFilled: false,
            isClosed: true);
        var fillScale = 1 - SmoothStep(Math.Clamp(
            (linkAmount - 0.08) / 0.92,
            0,
            1));
        if (fillScale > 0.005)
        {
            // The frozen outline has already consumed the point coordinates.
            for (var index = 0; index < samples; index++)
                outlinePoints[index] = Lerp(_position, outlinePoints[index], fillScale);
            var fill = CreatePolylineGeometry(
                outlinePoints,
                isFilled: true,
                isClosed: true);
            context.DrawGeometry(_accentBrush, null, fill);
        }

        DrawGlow(context, outline);
        context.DrawGeometry(null, _outlinePen, outline);
        if (linkAmount > 0.001)
        {
            var linkPen = new Pen(
                _accentBrush,
                _accentPen.Thickness * linkAmount)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            linkPen.Freeze();
            context.DrawGeometry(null, linkPen, outline);
        }
    }

    private void DrawLinkTextMorph(
        DrawingContext context,
        double textAmount)
    {
        var amount = SmoothStep(textAmount);
        if (_settings.LinkStyle == LinkCursorStyle.Hand)
        {
            // 手型连续收拢为带微衬线的垂直工字梁：食指竖直拉长、其余部分向中心轴收敛。
            Span<Point> handPoints = stackalloc Point[HandContourLength];
            BuildHandContourPoints(handPoints, 0, 0);
            var top = Offset(0, -11);
            var bottom = Offset(0, 11);
            const int samples = 36;
            Span<Point> morphPoints = stackalloc Point[samples];
            ResamplePolygon(handPoints, morphPoints);
            for (var index = 0; index < samples; index++)
            {
                var t = index / (double)samples;
                var toPoint = t <= 0.5
                    ? Lerp(top, bottom, t * 2)
                    : Lerp(bottom, top, (t - 0.5) * 2);
                morphPoints[index] = Lerp(morphPoints[index], toPoint, amount);
            }

            if (amount < 0.72)
            {
                var handGeom = CreatePolylineGeometry(morphPoints, isFilled: true, isClosed: true);
                DrawGlow(context, handGeom);
                context.DrawGeometry(null, _outlinePen, handGeom);
                var fillOpacity = 1 - SmoothStep(Math.Clamp(amount / 0.72, 0, 1));
                if (fillOpacity > 0.01)
                {
                    context.PushOpacity(fillOpacity);
                    context.DrawGeometry(_accentBrush, null, handGeom);
                    context.Pop();
                }
            }

            var lineOpacity = SmoothStep(Math.Clamp((amount - 0.35) / 0.65, 0, 1));
            if (lineOpacity > 0.01)
            {
                var serifWidth = 2.4 * SmoothStep(Math.Clamp((amount - 0.55) / 0.45, 0, 1));
                var topY = Lerp(0, -11, amount);
                var bottomY = Lerp(20, 11, amount);
                var beamGeom = CreateTextGeometry(topY, bottomY, serifWidth);
                context.PushOpacity(lineOpacity);
                DrawLayeredStrokeGeometry(context, beamGeom);
                context.Pop();
            }
            return;
        }

        var rx = Lerp(8, 0, amount);
        var ry = Lerp(8, 11, amount);
        var serifHalfWidth = 2.4 * SmoothStep(Math.Clamp((amount - 0.55) / 0.45, 0, 1));
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            if (rx > 0.4)
            {
                AppendStretchedEllipseFigure(shape, rx, ry);
            }
            else
            {
                shape.BeginFigure(Offset(0, -ry), false, false);
                shape.LineTo(Offset(0, ry), true, false);
            }

            if (serifHalfWidth > 0.01)
            {
                shape.BeginFigure(Offset(-serifHalfWidth, -ry), false, false);
                shape.LineTo(Offset(serifHalfWidth, -ry), true, false);
                shape.BeginFigure(Offset(-serifHalfWidth, ry), false, false);
                shape.LineTo(Offset(serifHalfWidth, ry), true, false);
            }
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);
    }

    // The contour does not change between samples of the same frame. Measure
    // each edge just once and preserve the original interpolation order.
    private static void ResamplePolygon(ReadOnlySpan<Point> points, Span<Point> samples)
    {
        Span<double> lengths = stackalloc double[points.Length];
        var perimeter = 0d;
        for (var index = 0; index < points.Length; index++)
        {
            var next = (index + 1) % points.Length;
            lengths[index] = (points[next] - points[index]).Length;
            perimeter += lengths[index];
        }

        // Samples are ordered along the perimeter. Advance each edge at
        // most once, including collapsed edges during a shape transition.
        int edge = 0;
        double edgeStart = 0;
        for (var sample = 0; sample < samples.Length; sample++)
        {
            var target = sample / (double)samples.Length * perimeter;
            while (edge + 1 < points.Length && target > edgeStart + lengths[edge])
                edgeStart += lengths[edge++];
            var fraction = lengths[edge] <= 0 ? 0 : (target - edgeStart) / lengths[edge];
            samples[sample] = Lerp(points[edge], points[(edge + 1) % points.Length], fraction);
        }
    }

    private static StreamGeometry CreatePolylineGeometry(
        ReadOnlySpan<Point> points,
        bool isFilled,
        bool isClosed)
    {
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            shape.BeginFigure(points[0], isFilled, isClosed);
            for (var index = 1; index < points.Length; index++)
            {
                shape.LineTo(points[index], true, false);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private void DrawArrowRadialMorph(
        DrawingContext context,
        double radialAmount,
        CursorState radialState)
    {
        if (_settings.BaseStyle == CursorBaseStyle.Dot)
        {
            switch (radialState)
            {
                case CursorState.Crosshair:
                    DrawDotCrosshairMorph(context, radialAmount);
                    return;
                case CursorState.Forbidden:
                    DrawDotForbiddenMorph(context, radialAmount);
                    return;
            }
        }

        if (radialAmount < 0.5)
        {
            var contraction = SmoothStep(radialAmount * 2);
            context.PushTransform(new ScaleTransform(
                Lerp(1, 0.12, contraction),
                Lerp(1, 0.12, contraction),
                _position.X,
                _position.Y));
            DrawBaseStyle(context);
            context.Pop();
            return;
        }

        var expansion = SmoothStep((radialAmount - 0.5) * 2);
        context.PushTransform(new ScaleTransform(
            Lerp(0.12, 1, expansion),
            Lerp(0.12, 1, expansion),
            _position.X,
            _position.Y));
        switch (radialState)
        {
            case CursorState.Crosshair:
                DrawCrosshair(context);
                break;
            case CursorState.Forbidden:
                DrawForbidden(context);
                break;
            default:
                DrawLink(context);
                break;
        }
        context.Pop();
    }

    private void DrawDotCrosshairMorph(
        DrawingContext context,
        double crosshairAmount)
    {
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, 4, 4);
            AppendCrosshairArms(shape, crosshairAmount);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);

        if (crosshairAmount < 0.999)
        {
            context.PushOpacity(1 - crosshairAmount);
            context.DrawEllipse(
                _accentBrush,
                null,
                _position,
                4,
                4);
            context.Pop();
        }
    }

    private void DrawDotForbiddenMorph(
        DrawingContext context,
        double forbiddenAmount)
    {
        var radius = Lerp(4, 9, forbiddenAmount);
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, radius, radius);
            AppendForbiddenSlash(shape, radius, forbiddenAmount);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);

        if (forbiddenAmount < 0.999)
        {
            context.PushOpacity(1 - forbiddenAmount);
            context.DrawEllipse(
                _accentBrush,
                null,
                _position,
                radius,
                radius);
            context.Pop();
        }
    }

    private void DrawLinkCrosshairMorph(
        DrawingContext context,
        double crosshairAmount)
    {
        if (_settings.LinkStyle == LinkCursorStyle.Hand)
        {
            DrawHandRadialMorph(context, crosshairAmount, CursorState.Crosshair);
            return;
        }

        var radius = Lerp(8, 4, crosshairAmount);
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, radius, radius);
            AppendCrosshairArms(shape, crosshairAmount);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);
    }

    private void DrawLinkForbiddenMorph(
        DrawingContext context,
        double forbiddenAmount)
    {
        if (_settings.LinkStyle == LinkCursorStyle.Hand)
        {
            DrawHandRadialMorph(context, forbiddenAmount, CursorState.Forbidden);
            return;
        }

        var radius = Lerp(8, 9, forbiddenAmount);
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, radius, radius);
            AppendForbiddenSlash(shape, radius, forbiddenAmount);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);
    }

    private void DrawHandRadialMorph(
        DrawingContext context,
        double radialAmount,
        CursorState radialState)
    {
        if (radialAmount < 0.5)
        {
            var contraction = SmoothStep(radialAmount * 2);
            context.PushTransform(new ScaleTransform(
                Lerp(1, 0.14, contraction),
                Lerp(1, 0.14, contraction),
                _position.X,
                _position.Y));
            DrawHand(context);
            context.Pop();
            return;
        }

        var expansion = SmoothStep((radialAmount - 0.5) * 2);
        context.PushTransform(new ScaleTransform(
            Lerp(0.14, 1, expansion),
            Lerp(0.14, 1, expansion),
            _position.X,
            _position.Y));
        if (radialState == CursorState.Crosshair)
        {
            DrawCrosshair(context);
        }
        else
        {
            DrawForbidden(context);
        }
        context.Pop();
    }

    private void DrawCrosshairForbiddenMorph(
        DrawingContext context,
        double forbiddenAmount)
    {
        var radius = Lerp(4, 9, forbiddenAmount);
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, radius, radius);
            AppendCrosshairArms(shape, 1 - forbiddenAmount);
            AppendForbiddenSlash(shape, radius, forbiddenAmount);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);
    }

    private void DrawArrowAppStartingMorph(
        DrawingContext context,
        double appStartingAmount)
    {
        DrawBaseStyle(context);
        if (appStartingAmount <= 0.001)
        {
            return;
        }

        context.PushOpacity(appStartingAmount);
        DrawSpinningLine(
            context,
            DeformTipPoint(Offset(17, -4)),
            innerRadius: 1.5,
            outerRadius: Lerp(1.8, 7, appStartingAmount),
            phaseDegrees: 35);
        context.Pop();
    }

    private void DrawArrowHelpMorph(
        DrawingContext context,
        double helpAmount)
    {
        DrawBaseStyle(context);
        if (helpAmount <= 0.001)
        {
            return;
        }

        context.PushOpacity(helpAmount);
        context.PushTransform(new ScaleTransform(
            helpAmount,
            helpAmount,
            _position.X + 17,
            _position.Y - 4));
        DrawHelpBadge(context);
        context.Pop();
        context.Pop();
    }

    private void DrawWaitAppStartingMorph(
        DrawingContext context,
        double appStartingAmount)
    {
        if (appStartingAmount > 0.001)
        {
            context.PushTransform(new ScaleTransform(
                appStartingAmount,
                appStartingAmount,
                _position.X,
                _position.Y));
            DrawBaseStyle(context);
            context.Pop();
        }

        DrawSpinningLine(
            context,
            Lerp(_position, DeformTipPoint(Offset(17, -4)), appStartingAmount),
            innerRadius: Lerp(2, 1.5, appStartingAmount),
            outerRadius: Lerp(11, 7, appStartingAmount),
            phaseDegrees: Lerp(0, 35, appStartingAmount));
    }

    private void AppendStretchedEllipseFigure(
        StreamGeometryContext shape,
        double radiusX,
        double radiusY,
        bool isFilled = false)
    {
        var first = DeformRadialPoint(Offset(radiusX, 0));
        shape.BeginFigure(first, isFilled, isClosed: true);
        for (var index = 1; index < UnitCircle.Length; index++)
        {
            var unit = UnitCircle[index];
            var raw = Offset(unit.X * radiusX, unit.Y * radiusY);
            shape.LineTo(DeformRadialPoint(raw), true, false);
        }
    }

    private void AppendCrosshairArms(
        StreamGeometryContext shape,
        double amount)
    {
        if (amount <= 0.005)
        {
            return;
        }

        var inner = Math.Max(3.2, 4 - _click.LeftDeformation * 0.8);
        var outer = Lerp(inner, 10 + _click.RightDeformation * 1.2, amount);
        AppendRadialLine(shape, Offset(-outer, 0), Offset(-inner, 0));
        AppendRadialLine(shape, Offset(inner, 0), Offset(outer, 0));
        AppendRadialLine(shape, Offset(0, -outer), Offset(0, -inner));
        AppendRadialLine(shape, Offset(0, inner), Offset(0, outer));
    }

    private void AppendForbiddenSlash(
        StreamGeometryContext shape,
        double ringRadius,
        double amount)
    {
        // 斜杠满幅端点精确落在圆环中心线上，与圆环共用一次外描边形成整体轮廓。
        var extent = ringRadius * Sqrt2Over2 * amount;
        if (extent > 0.01)
        {
            AppendRadialLine(
                shape,
                Offset(-extent, -extent),
                Offset(extent, extent));
        }
    }

    private void AppendRadialLine(
        StreamGeometryContext shape,
        Point from,
        Point to)
    {
        shape.BeginFigure(DeformRadialPoint(from), isFilled: false, isClosed: false);
        shape.LineTo(DeformRadialPoint(to), isStroked: true, isSmoothJoin: false);
    }

    private static bool IsArrowState(CursorState state) =>
        state is CursorState.Arrow or CursorState.UpArrow;

    private static bool IsResizeState(CursorState state) =>
        state is CursorState.ResizeHorizontal
            or CursorState.ResizeVertical
            or CursorState.ResizeDiagonalDown
            or CursorState.ResizeDiagonalUp;

    private static bool TryGetResizeAngle(
        CursorState state,
        out double angle)
    {
        angle = state switch
        {
            CursorState.ResizeHorizontal => 0,
            CursorState.ResizeVertical => 90,
            CursorState.ResizeDiagonalDown => 45,
            CursorState.ResizeDiagonalUp => -45,
            _ => double.NaN
        };
        return !double.IsNaN(angle);
    }

    private static double LerpAngle(
        double from,
        double to,
        double amount)
    {
        var difference = (to - from + 540) % 360 - 180;
        return from + difference * amount;
    }

    private void DrawState(DrawingContext context, CursorState state)
    {
        var useGenericMorph =
            _stateFoldAmount > 0.001 &&
            state is not CursorState.Arrow
                and not CursorState.Unknown
                and not CursorState.Text;
        if (useGenericMorph && _stateFoldAmount >= 0.92)
        {
            DrawText(context);
            return;
        }

        if (useGenericMorph)
        {
            var angle = state switch
            {
                CursorState.ResizeHorizontal => 90,
                CursorState.ResizeDiagonalDown => 45,
                CursorState.ResizeDiagonalUp => 135,
                _ => 0
            };
            if (angle != 0)
            {
                context.PushTransform(new RotateTransform(
                    angle * _stateFoldAmount,
                    _position.X,
                    _position.Y));
            }

            context.PushTransform(new ScaleTransform(
                1 - _stateFoldAmount * 0.9,
                1 + _stateFoldAmount * 0.1,
                _position.X,
                _position.Y));
        }

        switch (state)
        {
            case CursorState.Link:
                DrawLink(context);
                break;
            case CursorState.Text:
                DrawText(context);
                break;
            case CursorState.Crosshair:
                DrawCrosshair(context);
                break;
            case CursorState.Wait:
                DrawWait(context);
                break;
            case CursorState.AppStarting:
                DrawAppStarting(context);
                break;
            case CursorState.Help:
                DrawHelp(context);
                break;
            case CursorState.Forbidden:
                DrawForbidden(context);
                break;
            case CursorState.Move:
                DrawMove(context);
                break;
            case CursorState.ResizeHorizontal:
                DrawResize(context, 0);
                break;
            case CursorState.ResizeVertical:
                DrawResize(context, 90);
                break;
            case CursorState.ResizeDiagonalDown:
                DrawResize(context, 45);
                break;
            case CursorState.ResizeDiagonalUp:
                DrawResize(context, -45);
                break;
            default:
                DrawBaseStyle(context);
                break;
        }

        if (useGenericMorph)
        {
            context.Pop();
            var angle = state switch
            {
                CursorState.ResizeHorizontal => 90,
                CursorState.ResizeDiagonalDown => 45,
                CursorState.ResizeDiagonalUp => 135,
                _ => 0
            };
            if (angle != 0)
            {
                context.Pop();
            }
        }
    }

    private void DrawBaseStyle(DrawingContext context)
    {
        switch (_settings.BaseStyle)
        {
            case CursorBaseStyle.Dot:
                DrawDot(context);
                break;
            case CursorBaseStyle.Chevron:
                DrawChevron(context);
                break;
            case CursorBaseStyle.CutArrow:
                DrawCutArrow(context);
                break;
            case CursorBaseStyle.WindowsArrow:
                DrawWindowsArrow(context);
                break;
            case CursorBaseStyle.AdaptiveArrow:
            default:
                DrawCutArrow(context);
                break;
        }
    }

    private void DrawChevron(DrawingContext context)
    {
        var foldProgress = SmoothStep(Math.Clamp(
            _stateFoldAmount / 0.62,
            0,
            1));
        var alignProgress = SmoothStep(Math.Clamp(
            (_stateFoldAmount - 0.62) / 0.38,
            0,
            1));
        var tip = Offset(1, 1);
        var sharedOuter = Offset(10, 13);
        var leftOuter = Lerp(
            Offset(6, 16),
            sharedOuter,
            foldProgress);
        var rightOuter = Lerp(
            Offset(14, 10),
            sharedOuter,
            foldProgress);
        var alignedTip = Lerp(
            tip,
            Offset(0, -11),
            alignProgress);
        var alignedOuter = Lerp(
            sharedOuter,
            Offset(0, 11),
            alignProgress);
        leftOuter = Lerp(leftOuter, alignedOuter, alignProgress);
        rightOuter = Lerp(rightOuter, alignedOuter, alignProgress);
        var pressVisibility = 1 - _stateFoldAmount;
        var leftPress = LeftPressAmount * pressVisibility;
        var rightPress = RightPressAmount * pressVisibility;
        var middlePress = MiddlePressAmount * pressVisibility;
        leftOuter = Lerp(leftOuter, alignedTip, _click.LeftDeformation * pressVisibility * 0.3);
        rightOuter = Lerp(rightOuter, alignedTip, _click.RightDeformation * pressVisibility * 0.3);

        var rawTip = alignedTip;
        var rawLeft = leftOuter;
        var rawRight = rightOuter;
        alignedTip = DeformTipPoint(alignedTip);
        leftOuter = DeformTipPoint(leftOuter);
        rightOuter = DeformTipPoint(rightOuter);

        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            shape.BeginFigure(leftOuter, false, false);
            if (_finder.Active)
            {
                DrawFlexibleEdge(shape, rawLeft, rawTip);
                DrawFlexibleEdge(shape, rawTip, rawRight);
            }
            else
            {
                shape.LineTo(alignedTip, true, false);
                shape.LineTo(rightOuter, true, false);
            }
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);

        if (leftPress > 0.01)
        {
            context.PushOpacity(leftPress);
            context.DrawLine(
                _leftPressGradientPen,
                leftOuter,
                alignedTip);
            context.Pop();
        }
        if (rightPress > 0.01)
        {
            context.PushOpacity(rightPress);
            context.DrawLine(
                _rightPressGradientPen,
                alignedTip,
                rightOuter);
            context.Pop();
        }
        if (middlePress > 0.01)
        {
            context.PushOpacity(middlePress * 0.85);
            context.DrawGeometry(null, _middlePressPen, geometry);
            context.Pop();
        }
    }

    private void DrawCutArrow(DrawingContext context)
    {
        var morph = SmoothStep(_stateFoldAmount);
        var pressVisibility = 1 - morph;
        var leftPress = LeftPressAmount * pressVisibility;
        var rightPress = RightPressAmount * pressVisibility;
        var middlePress = MiddlePressAmount * pressVisibility;

        Point PressedOffset(double x, double y)
        {
            const double anchorX = 1;
            const double anchorY = 1;
            var pressScale = 1 - _click.ArrowCompression * pressVisibility * 0.13;
            return Offset(
                anchorX + (x - anchorX) * pressScale,
                anchorY + (y - anchorY) * pressScale);
        }

        // Mirror the right corner's vertical travel onto the left corner's X axis.
        // The inside notch follows each corner on the other axis.
        var (leftInset, rightInset) = _click.CutCornerOffsets;
        leftInset *= pressVisibility;
        rightInset *= pressVisibility;
        Point Corner(Point p) => _finder.Active ? p : DeformTipPoint(p);
        ReadOnlySpan<Point> points = stackalloc Point[]
        {
            Corner(Lerp(PressedOffset(1, 1), Offset(-0.8, -11), morph)),
            Corner(Lerp(
                PressedOffset(5 + leftInset, 18),
                Offset(-0.8, 11),
                morph)),
            Corner(Lerp(
                PressedOffset(9 + rightInset, 11 + leftInset),
                Offset(0.8, 11),
                morph)),
            Corner(Lerp(
                PressedOffset(17, 10 + rightInset),
                Offset(0.8, -11),
                morph))
        };
        var geometry = _finder.Active
            ? CreateJellyOutline(points)
            : CreatePolylineGeometry(points, isFilled: true, isClosed: true);
        DrawGlow(context, geometry);
        context.DrawGeometry(null, _outlinePen, geometry);
        context.DrawGeometry(_accentBrush, null, geometry);
        if (leftPress > 0.01)
        {
            context.PushOpacity(leftPress * 0.45);
            context.DrawGeometry(
                _leftPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
        if (rightPress > 0.01)
        {
            context.PushOpacity(rightPress * 0.9);
            context.DrawGeometry(
                _rightPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
        if (middlePress > 0.01)
        {
            context.PushOpacity(middlePress * 0.75);
            context.DrawGeometry(
                _middlePressBrush,
                null,
                geometry);
            context.Pop();
        }
    }

    private void DrawDot(DrawingContext context)
    {
        var radius =
            4 - _click.LeftDeformation * 1.15 + _click.RightDeformation * 0.75;
        var morph = SmoothStep(_stateFoldAmount);
        var radiusX = Lerp(Math.Max(2.2, radius), 0.8, morph);
        var radiusY = Lerp(Math.Max(2.2, radius), 11, morph);
        var geometry = CreateStretchedEllipseGeometry(radiusX, radiusY);

        DrawGlow(context, geometry);
        context.DrawGeometry(_accentBrush, _outlinePen, geometry);
        if (RightPressAmount * (1 - morph) > 0.01)
        {
            context.PushOpacity(
                RightPressAmount * (1 - morph) * 0.9);
            context.DrawGeometry(
                _rightPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
        if (MiddlePressAmount * (1 - morph) > 0.01)
        {
            context.PushOpacity(
                MiddlePressAmount * (1 - morph) * 0.75);
            context.DrawGeometry(
                _middlePressBrush,
                null,
                geometry);
            context.Pop();
        }
    }

    private void DrawWindowsArrow(DrawingContext context)
    {
        var morph = SmoothStep(_stateFoldAmount);
        var pressVisibility = 1 - morph;
        var leftPress = LeftPressAmount * pressVisibility;
        var middlePress = MiddlePressAmount * pressVisibility;
        Point PressedOffset(double x, double y)
        {
            const double anchorX = 0;
            const double anchorY = 0;
            var pressScale = 1 - _click.ArrowCompression * pressVisibility * 0.11;
            return Offset(
                anchorX + (x - anchorX) * pressScale,
                anchorY + (y - anchorY) * pressScale);
        }
        // Fold only the two outer shoulders. The tip, inside corners and
        // both ends of the stem stay fixed through the press and rebound.
        var fold = _click.WindowsWingFold * pressVisibility;
        Point Corner(Point p) => _finder.Active ? p : DeformTipPoint(p);
        ReadOnlySpan<Point> points = stackalloc Point[]
        {
            Corner(Lerp(PressedOffset(0, 0), Offset(-0.8, -11), morph)),
            Corner(Lerp(
                PressedOffset(0.5 + 2.65 * fold, 20 - 2.8 * fold),
                Offset(-0.8, 11),
                morph)),
            Corner(Lerp(PressedOffset(5, 15), Offset(-0.3, 11), morph)),
            Corner(Lerp(PressedOffset(8, 22), Offset(0, 11), morph)),
            Corner(Lerp(PressedOffset(12, 20), Offset(0.8, 11), morph)),
            Corner(Lerp(PressedOffset(9, 13), Offset(0.8, -11), morph)),
            Corner(Lerp(
                PressedOffset(17 - 3.2 * fold, 13 - 0.65 * fold),
                Offset(0.3, -11),
                morph))
        };

        var geometry = _finder.Active
            ? CreateJellyOutline(points)
            : CreatePolylineGeometry(points, isFilled: true, isClosed: true);
        DrawGlow(context, geometry);
        context.DrawGeometry(null, _outlinePen, geometry);
        context.DrawGeometry(_accentBrush, null, geometry);
        if (leftPress > 0.01)
        {
            context.PushOpacity(leftPress * 0.45);
            context.DrawGeometry(
                _leftPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
        if (RightPressAmount * pressVisibility > 0.01)
        {
            context.PushOpacity(
                RightPressAmount * pressVisibility * 0.92);
            context.DrawGeometry(
                _rightPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
        if (middlePress > 0.01)
        {
            context.PushOpacity(middlePress * 0.75);
            context.DrawGeometry(
                _middlePressBrush,
                null,
                geometry);
            context.Pop();
        }
    }

    private StreamGeometry CreateStretchedEllipseGeometry(
        double radiusX,
        double radiusY)
    {
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
            AppendStretchedEllipseFigure(shape, radiusX, radiusY, isFilled: true);
        geometry.Freeze();
        return geometry;
    }

    private void DrawLink(DrawingContext context)
    {
        if (_settings.LinkStyle == LinkCursorStyle.Hand)
        {
            DrawHand(context);
            return;
        }

        // 极简圆环：左键按下外环克制收紧且圆心浮现微核点，松开伴随柔和回弹。
        var radius = Math.Max(5.8, 8.0 - _click.LeftDeformation * 1.45 + _click.RightDeformation * 0.5);
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, radius, radius);
        }
        geometry.Freeze();

        DrawLayeredStrokeGeometry(context, geometry);

        if (RightPressAmount > 0.01)
        {
            context.PushOpacity(RightPressAmount * 0.9);
            context.DrawGeometry(null, _rightPressGradientPen, geometry);
            context.Pop();
        }

        if (MiddlePressAmount > 0.01)
        {
            context.PushOpacity(MiddlePressAmount * 0.85);
            context.DrawGeometry(null, _middlePressPen, geometry);
            context.Pop();
        }

        var coreRadius = Math.Max(LeftPressAmount, MiddlePressAmount * 0.85) * 2.1;
        if (coreRadius > 0.1)
        {
            var coreBrush = MiddlePressAmount > LeftPressAmount
                ? _middlePressBrush
                : _accentBrush;
            context.DrawEllipse(coreBrush, null, _position, coreRadius, coreRadius);
        }
    }

    private void DrawHand(DrawingContext context)
    {
        // 食指尖精确锁定在热点 _position：左键按下手掌向指尖压紧、右键微倾并染色、中键居中微缩。
        var rightTilt = _click.RightDeformation * 5.0;
        var hasRightTilt = Math.Abs(rightTilt) > 0.05;
        if (hasRightTilt)
        {
            context.PushTransform(PressRotation(rightTilt, _position));
        }

        Span<Point> points = stackalloc Point[HandContourLength];
        BuildHandContourPoints(points, _click.LeftDeformation, _click.RightDeformation);
        var geometry = CreatePolylineGeometry(points, isFilled: true, isClosed: true);
        DrawGlow(context, geometry);
        context.DrawGeometry(null, _outlinePen, geometry);
        context.DrawGeometry(_accentBrush, null, geometry);

        if (LeftPressAmount > 0.01)
        {
            context.PushOpacity(LeftPressAmount * 0.45);
            context.DrawGeometry(_leftPressGradientBrush, null, geometry);
            context.Pop();
        }
        if (RightPressAmount > 0.01)
        {
            context.PushOpacity(RightPressAmount * 0.9);
            context.DrawGeometry(_rightPressGradientBrush, null, geometry);
            context.Pop();
        }
        if (MiddlePressAmount > 0.01)
        {
            context.PushOpacity(MiddlePressAmount * 0.78);
            context.DrawGeometry(_middlePressBrush, null, geometry);
            context.Pop();
        }

        if (hasRightTilt)
        {
            context.Pop();
        }
    }

    private static int HandContourLength => 2 * HandBaseControlPoints.Length - 1;

    private void BuildHandContourPoints(
        Span<Point> smoothed,
        double leftPress,
        double rightPress)
    {
        Span<Point> raw = stackalloc Point[HandBaseControlPoints.Length];
        var palmPressScaleY = 1.0 - leftPress * 0.14;
        var palmPressScaleX = 1.0 - leftPress * 0.07 + rightPress * 0.05;

        for (var i = 0; i < HandBaseControlPoints.Length; i++)
        {
            var (x, y) = HandBaseControlPoints[i];
            if (i == 0)
            {
                raw[i] = _position;
                continue;
            }

            // 拇指（索引 3-5）在右键按压时略张、左键按压时略收。
            var thumbExtraX = i is >= 3 and <= 5 ? (-rightPress * 0.8 + leftPress * 0.6) : 0;
            var scaledX = x * palmPressScaleX + thumbExtraX;
            var scaledY = y * palmPressScaleY;
            raw[i] = Offset(scaledX, scaledY);
        }

        // 单轮 Chaikin 圆角平滑（锚点 index 0 固定在食指尖不钝化），呈现流畅圆润的极简手感。
        smoothed[0] = DeformTipPoint(raw[0]);
        for (var i = 1; i < raw.Length; i++)
        {
            var current = raw[i];
            var next = raw[(i + 1) % raw.Length];
            var prev = raw[i - 1];
            var q = i == 1 ? Lerp(prev, current, 0.45) : Lerp(prev, current, 0.75);
            var r = i == raw.Length - 1 ? Lerp(current, next, 0.55) : Lerp(current, next, 0.25);
            smoothed[2 * i - 1] = DeformTipPoint(q);
            smoothed[2 * i] = DeformTipPoint(r);
        }
    }

    private double TextTilt()
    {
        var degrees = Math.Clamp(_velocity.X / 260.0, -4.2, 4.2);
        return Math.Abs(degrees) > 0.15 ? degrees : 0;
    }

    private void DrawText(DrawingContext context)
    {
        // 精致极简工字梁：合并为单个 StreamGeometry 分层描边，彻底消除衬线与竖杆交点处被黑边切割成 3 段的问题。
        var tiltDegrees = TextTilt();
        var hasTilt = tiltDegrees != 0;
        if (hasTilt)
        {
            context.PushTransform(new RotateTransform(
                tiltDegrees,
                _position.X,
                _position.Y));
        }

        var halfHeight = 11.0 - _click.LeftDeformation * 1.2;
        var serifHalfWidth = 2.4 - _click.LeftDeformation * 0.6;
        var geometry = CreateTextGeometry(-halfHeight, halfHeight, serifHalfWidth);
        DrawLayeredStrokeGeometry(
            context,
            geometry,
            leftPressOpacity: LeftPressAmount * 0.65,
            rightPressOpacity: RightPressAmount * 0.85);

        if (hasTilt)
        {
            context.Pop();
        }
    }

    private StreamGeometry CreateTextGeometry(
        double topY,
        double bottomY,
        double serifHalfWidth)
    {
        if (_feedback.Wheel != 0)
        {
            topY = PullFromCenter(topY);
            bottomY = PullFromCenter(bottomY);
        }
        var key = (_position, topY, bottomY, serifHalfWidth);
        if (_beamGeometry != null && _beamKey == key) return _beamGeometry;
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            shape.BeginFigure(Offset(0, topY), false, false);
            shape.LineTo(Offset(0, bottomY), true, false);
            if (serifHalfWidth > 0.01)
            {
                shape.BeginFigure(Offset(-serifHalfWidth, topY), false, false);
                shape.LineTo(Offset(serifHalfWidth, topY), true, false);
                shape.BeginFigure(Offset(-serifHalfWidth, bottomY), false, false);
                shape.LineTo(Offset(serifHalfWidth, bottomY), true, false);
            }
        }
        geometry.Freeze();
        _beamKey = key;
        return _beamGeometry = geometry;
    }

    private void DrawCrosshair(DrawingContext context)
    {
        var centerRadius = Math.Max(2.8, 4 - _click.LeftDeformation * 0.9);
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, centerRadius, centerRadius);
            AppendCrosshairArms(shape, 1);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(
            context,
            geometry,
            leftPressOpacity: LeftPressAmount * 0.55,
            rightPressOpacity: RightPressAmount * 0.8);
    }

    private void DrawWait(DrawingContext context)
    {
        DrawSpinningLine(
            context,
            _position,
            innerRadius: 2,
            outerRadius: 11,
            phaseDegrees: 0);
    }

    private void DrawAppStarting(DrawingContext context)
    {
        DrawBaseStyle(context);
        DrawSpinningLine(
            context,
            DeformTipPoint(Offset(17, -4)),
            innerRadius: 1.5,
            outerRadius: 7,
            phaseDegrees: 35);
    }

    private void DrawHelp(DrawingContext context)
    {
        DrawBaseStyle(context);
        DrawHelpBadge(context);
    }

    private void DrawHelpBadge(DrawingContext context)
    {
        var center = DeformTipPoint(Offset(17, -4));
        const int arcSamples = 14;
        Span<Point> arcPoints = stackalloc Point[arcSamples + 2];
        for (var i = 0; i <= arcSamples; i++)
        {
            var angle = (-205 + 245.0 * i / arcSamples) * Math.PI / 180.0;
            arcPoints[i] = new Point(
                center.X + Math.Cos(angle) * 3.1,
                center.Y - 1.5 + Math.Sin(angle) * 3.1);
        }
        arcPoints[arcSamples + 1] = new Point(center.X, center.Y + 2.1);

        var arcGeometry = CreatePolylineGeometry(arcPoints, isFilled: false, isClosed: false);
        DrawLayeredStrokeGeometry(context, arcGeometry);

        var dotCenter = new Point(center.X, center.Y + 4.9);
        var dotRadius = Math.Max(0.95, _accentPen.Thickness * 0.55);
        context.DrawEllipse(_outlinePen.Brush, null, dotCenter, dotRadius + 0.85, dotRadius + 0.85);
        context.DrawEllipse(_accentBrush, null, dotCenter, dotRadius, dotRadius);
    }

    private void DrawSpinningLine(
        DrawingContext context,
        Point center,
        double innerRadius,
        double outerRadius,
        double phaseDegrees)
    {
        var angle = (_animationSeconds * 420 + phaseDegrees) % 360;
        var halfLength = Math.Max(
            0.5,
            (outerRadius - innerRadius) * 0.5);
        context.PushTransform(new RotateTransform(
            angle,
            center.X,
            center.Y));
        var key = (center, halfLength);
        if (_spinnerGeometry == null || _spinnerKey != key)
        {
            var geometry = new StreamGeometry();
            using (var shape = geometry.Open())
            {
                shape.BeginFigure(new Point(center.X, center.Y - halfLength), false, false);
                shape.LineTo(new Point(center.X, center.Y + halfLength), true, false);
            }
            geometry.Freeze();
            _spinnerKey = key;
            _spinnerGeometry = geometry;
        }
        DrawLayeredStrokeGeometry(context, _spinnerGeometry);
        context.Pop();
    }

    private void DrawForbidden(DrawingContext context)
    {
        // 禁止图标合并进同一个 StreamGeometry 分层描边，消除斜杠两端黑边切入圆环造成的 3 段割裂感。
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendStretchedEllipseFigure(shape, 9, 9);
            AppendForbiddenSlash(shape, 9, 1);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(context, geometry);
    }

    private void DrawMove(DrawingContext context)
    {
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendResizeArrows(shape, 0);
            AppendResizeArrows(shape, 90);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(
            context,
            geometry,
            leftPressOpacity: LeftPressAmount * 0.75);
    }

    private void DrawResize(DrawingContext context, double angle)
    {
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            AppendResizeArrows(shape, angle);
        }
        geometry.Freeze();
        DrawLayeredStrokeGeometry(
            context,
            geometry,
            leftPressOpacity: LeftPressAmount * 0.75);
    }

    private void AppendResizeArrows(StreamGeometryContext shape, double angleDegrees)
    {
        var tension = _click.LeftDeformation * 1.6;
        var extent = 10 + tension;
        var headBack = 6 + tension;
        var rad = angleDegrees * Math.PI / 180.0;
        var cos = Math.Cos(rad);
        var sin = Math.Sin(rad);

        Point RotateLocal(double x, double y) =>
            DeformRadialPoint(Offset(x * cos - y * sin, x * sin + y * cos));

        var leftTip = RotateLocal(-extent, 0);
        var rightTip = RotateLocal(extent, 0);

        shape.BeginFigure(leftTip, false, false);
        shape.LineTo(rightTip, true, false);

        shape.BeginFigure(RotateLocal(-headBack, -3), false, false);
        shape.LineTo(leftTip, true, false);
        shape.LineTo(RotateLocal(-headBack, 3), true, false);

        shape.BeginFigure(RotateLocal(headBack, -3), false, false);
        shape.LineTo(rightTip, true, false);
        shape.LineTo(RotateLocal(headBack, 3), true, false);
    }

    private void DrawLayeredStrokeGeometry(
        DrawingContext context,
        Geometry geometry,
        double leftPressOpacity = 0,
        double rightPressOpacity = 0)
    {
        DrawGlow(context, geometry);
        context.DrawGeometry(null, _outlinePen, geometry);

        if (_accent.A < 255)
        {
            // 若主色含半透明通道，先在独立不透明度层绘制不透明内芯，避免连接交点颜色变深。
            context.PushOpacity(_accent.A / 255.0);
            context.DrawGeometry(null, _opaqueAccentPen, geometry);
            context.Pop();
        }
        else
        {
            context.DrawGeometry(null, _accentPen, geometry);
        }

        if (leftPressOpacity > 0.01)
        {
            context.PushOpacity(leftPressOpacity);
            context.DrawGeometry(null, _leftPressGradientPen, geometry);
            context.Pop();
        }

        if (rightPressOpacity > 0.01)
        {
            context.PushOpacity(rightPressOpacity);
            context.DrawGeometry(null, _rightPressGradientPen, geometry);
            context.Pop();
        }
    }

    private void DrawGlow(DrawingContext context, Geometry geometry)
    {
        if (_glowPen is not null)
        {
            context.DrawGeometry(null, _glowPen, geometry);
        }
    }

    private bool HasInsetTip =>
        (_state is CursorState.Arrow or CursorState.Unknown or CursorState.Help or CursorState.AppStarting) &&
        (_settings.BaseStyle is CursorBaseStyle.CutArrow or CursorBaseStyle.Chevron or CursorBaseStyle.AdaptiveArrow);

    // Interpolate the actual bent midpoint. A straight segment between two
    // displaced corners would look like a rigid tilt when the tail is pulled.
    private void DrawFlexibleEdge(StreamGeometryContext shape, Point from, Point to)
    {
        var midpoint = DeformTipPoint(Lerp(from, to, .5));
        var end = DeformTipPoint(to);
        var chord = Lerp(DeformTipPoint(from), end, .5);
        shape.QuadraticBezierTo(midpoint + (midpoint - chord), end, true, true);
    }

    private StreamGeometry CreateJellyOutline(ReadOnlySpan<Point> corners)
    {
        var outline = new StreamGeometry();
        var softness = .21 * _finder.Jelly.Amount;
        using (var shape = outline.Open())
        {
            // Keep the tip sharp and immobile. The two wings and notch soften
            // under tension and recover their original contour at rest.
            var previous = corners[0];
            shape.BeginFigure(DeformTipPoint(previous), true, true);
            for (var i = 1; i < corners.Length; i++)
            {
                var corner = corners[i];
                var entry = Lerp(corner, corners[i - 1], softness);
                var exit = Lerp(corner, corners[(i + 1) % corners.Length], softness);
                DrawFlexibleEdge(shape, previous, entry);
                shape.QuadraticBezierTo(DeformTipPoint(corner), DeformTipPoint(exit), true, true);
                previous = exit;
            }
            DrawFlexibleEdge(shape, previous, corners[0]);
        }
        outline.Freeze();
        return outline;
    }

    private Point DeformTipPoint(Point point)
    {
        if (_finder.Active)
        {
            var anchor = HasInsetTip ? Offset(1, 1) : _position;
            var spine = _state == CursorState.Link ? new Vector2(2, 21)
                : _settings.BaseStyle == CursorBaseStyle.WindowsArrow ? new Vector2(10, 21)
                : new Vector2(10, 13);
            var local = new Vector2((float)(point.X - anchor.X), (float)(point.Y - anchor.Y));
            var warped = _finder.Jelly.WarpArrow(local, spine);
            return new Point(anchor.X + warped.X, anchor.Y + warped.Y);
        }
        if (_activeDragOffset.LengthSquared() < 0.000001f)
        {
            return point;
        }

        var deformed = VisualInertia.ApplyAnchoredDrag(
            new Vector2((float)point.X, (float)point.Y),
            new Vector2((float)_position.X, (float)_position.Y),
            _activeDragOffset);
        return new Point(deformed.X, deformed.Y);
    }

    private Point DeformRadialPoint(Point point)
    {
        if (_feedback.Wheel != 0)
            point.Y = _position.Y + PullFromCenter(point.Y - _position.Y);
        if (_finder.Active)
        {
            var local = new Vector2((float)(point.X - _position.X), (float)(point.Y - _position.Y));
            var warped = _finder.Jelly.WarpRadial(local);
            return Offset(warped.X, warped.Y);
        }
        if (_settings.VelocityStretchStrength <= 0.001 ||
            _inertiaAmount.LengthSquared() < 0.000001f)
        {
            return point;
        }

        if (!_radialReady)
        {
            _radial = new VisualInertia.RadialTransform(_inertiaAmount, _settings.VelocityStretchStrength);
            _radialReady = true;
        }
        var deformed = _radial.Apply(
            new Vector2((float)point.X, (float)point.Y),
            new Vector2((float)_position.X, (float)_position.Y));
        return new Point(deformed.X, deformed.Y);
    }

    private void DrawDiagnostics(DrawingContext context)
    {
        var text = string.Create(
            CultureInfo.InvariantCulture,
            $"MorphCursor / {_settings.Preset}\n{_state}  {_framesPerSecond:0} FPS  {_updateMilliseconds:0.00} ms");
        var formatted = new FormattedText(
            text,
            CultureInfo.InvariantCulture,
            System.Windows.FlowDirection.LeftToRight,
            DiagnosticTypeface,
            12,
            _diagnosticTextBrush,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        var bounds = new Rect(
            14,
            14,
            formatted.Width + 20,
            formatted.Height + 14);
        context.DrawRoundedRectangle(
            _diagnosticBackgroundBrush,
            null,
            bounds,
            8,
            8);
        context.DrawText(formatted, new Point(24, 21));
    }

    private void BuildResources(Color outline)
    {
        _accentBrush = Freeze(new SolidColorBrush(_accent));
        _opaqueAccentBrush = Freeze(new SolidColorBrush(
            Color.FromRgb(_accent.R, _accent.G, _accent.B)));
        _leftPressGradientBrush = Freeze(CreatePressGradient(
            new Point(0, 1),
            new Point(1, 0)));
        _rightPressGradientBrush = Freeze(CreatePressGradient(
            new Point(0, 0),
            new Point(1, 1)));
        _middlePressBrush = Freeze(new SolidColorBrush(
            BlendColor(_accent, _rightClick, 0.5)));

        _accentPen = Freeze(new Pen(
            _accentBrush,
            _settings.StrokeWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        });
        _opaqueAccentPen = Freeze(new Pen(
            _opaqueAccentBrush,
            _settings.StrokeWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        });
        _leftPressGradientPen = Freeze(new Pen(
            _leftPressGradientBrush,
            _settings.StrokeWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        });
        _rightPressGradientPen = Freeze(new Pen(
            _rightPressGradientBrush,
            _settings.StrokeWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        });
        _middlePressPen = Freeze(new Pen(
            _middlePressBrush,
            _settings.StrokeWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        });
        _outlinePen = Freeze(new Pen(
            new SolidColorBrush(outline),
            _settings.StrokeWidth + 2.2)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        });

        if (_settings.GlowStrength > 0.01)
        {
            var glowAlpha = (byte)Math.Clamp(
                20 + _settings.GlowStrength * 35,
                0,
                110);
            var glowBrush = Freeze(new SolidColorBrush(
                Color.FromArgb(
                    glowAlpha,
                    _accent.R,
                    _accent.G,
                    _accent.B)));
            _glowPen = Freeze(new Pen(
                glowBrush,
                4 + _settings.GlowStrength * 4)
            {
                LineJoin = PenLineJoin.Round
            });
        }
        else
        {
            _glowPen = null;
        }

        _diagnosticTextBrush = Freeze(new SolidColorBrush(
            Color.FromArgb(235, 245, 248, 250)));
        _diagnosticBackgroundBrush = Freeze(new SolidColorBrush(
            Color.FromArgb(205, 15, 20, 26)));
    }

    private LinearGradientBrush CreatePressGradient(
        Point start,
        Point end)
    {
        var middle = BlendColor(_accent, _rightClick, 0.52);
        return new LinearGradientBrush(
            new GradientStopCollection
            {
                new(_accent, 0),
                new(middle, 0.48),
                new(_rightClick, 1)
            },
            start,
            end);
    }

    private static Color BlendColor(
        Color from,
        Color to,
        double amount)
    {
        var clamped = Math.Clamp(amount, 0, 1);
        return Color.FromArgb(
            (byte)Math.Round(Lerp(from.A, to.A, clamped)),
            (byte)Math.Round(Lerp(from.R, to.R, clamped)),
            (byte)Math.Round(Lerp(from.G, to.G, clamped)),
            (byte)Math.Round(Lerp(from.B, to.B, clamped)));
    }

    private Point Offset(double x, double y) =>
        new(_position.X + x, _position.Y + y);

    private static Point Lerp(Point from, Point to, double amount) =>
        new(
            from.X + (to.X - from.X) * amount,
            from.Y + (to.Y - from.Y) * amount);

    private static double Lerp(double from, double to, double amount) =>
        from + (to - from) * amount;

    private static double SmoothStep(double value)
    {
        var clamped = Math.Clamp(value, 0, 1);
        return clamped * clamped * (3 - 2 * clamped);
    }

    private static T Freeze<T>(T freezable) where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}

using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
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
    private CursorSettings _settings = new();
    private Point _position;
    private CursorState _state = CursorState.Arrow;
    private CursorState _previousState = CursorState.Arrow;
    private Vector2 _velocity;
    private readonly VisualInertia _visualInertia = new();
    private Vector2 _inertiaAmount;
    private double _transitionProgress = 1;
    private double _leftPressAmount;
    private double _rightPressAmount;
    private double _stateFoldAmount;
    private double _animationSeconds;
    private bool _isVisible;
    private double _framesPerSecond;
    private double _updateMilliseconds;

    private Color _accent = Color.FromRgb(0x70, 0xF6, 0xD2);
    private Color _rightClick = Color.FromRgb(0xFF, 0x98, 0x7A);
    private Brush _accentBrush = Brushes.Aquamarine;
    private Brush _leftPressGradientBrush = Brushes.Aquamarine;
    private Brush _rightPressGradientBrush = Brushes.Coral;
    private Brush _diagnosticTextBrush = Brushes.White;
    private Brush _diagnosticBackgroundBrush = Brushes.Black;
    private Pen _accentPen = new(Brushes.Aquamarine, 2.2);
    private Pen _leftPressGradientPen = new(Brushes.Aquamarine, 2.2);
    private Pen _rightPressGradientPen = new(Brushes.Coral, 2.2);
    private Pen _outlinePen = new(Brushes.Black, 4);
    private Pen? _glowPen;

    internal double LeftPressAmount => _leftPressAmount;

    internal double RightPressAmount => _rightPressAmount;

    public void Configure(CursorSettings settings)
    {
        ApplySettings(settings);
    }

    public void ApplySettings(CursorSettings settings)
    {
        _settings = settings.Normalize();
        _accent = (Color)ColorConverter.ConvertFromString(_settings.AccentColor);
        _rightClick = (Color)ColorConverter.ConvertFromString(
            _settings.RightClickColor);
        BuildResources();

        InvalidateVisual();
    }

    public void SetVisible(bool visible)
    {
        if (_isVisible == visible)
        {
            return;
        }

        _isVisible = visible;
        if (!visible)
        {
            _visualInertia.Reset();
            _inertiaAmount = Vector2.Zero;
        }

        InvalidateVisual();
    }

    public void SetDiagnostics(bool visible)
    {
        ApplySettings(_settings with { ShowDiagnostics = visible });
    }

    public void UpdateCursor(
        Point position,
        CursorState state,
        bool leftPressed,
        bool rightPressed,
        double deltaSeconds,
        Vector2 velocity,
        double framesPerSecond,
        double updateMilliseconds)
    {
        var delta = Math.Clamp(deltaSeconds, 0, 0.05);
        _position = position;
        _velocity = velocity;
        _inertiaAmount = _visualInertia.Step(
            velocity,
            (float)delta,
            _settings.InertiaSpeed);
        _framesPerSecond = framesPerSecond;
        _updateMilliseconds = updateMilliseconds;
        _isVisible = true;
        _animationSeconds += delta;

        if (state != _state)
        {
            _previousState = _transitionProgress < 0.5
                ? _previousState
                : _state;
            _state = state;
            _transitionProgress = 0;
        }
        else
        {
            _transitionProgress = Math.Min(
                1,
                _transitionProgress + delta * _settings.TransitionSpeed);
        }

        var leftPressTarget = leftPressed ? 1d : 0d;
        var rightPressTarget = rightPressed ? 1d : 0d;
        var leftResponse = leftPressTarget > _leftPressAmount ? 42 : 18;
        var rightResponse = rightPressTarget > _rightPressAmount ? 36 : 16;
        var leftPressBlend = 1 - Math.Exp(-delta * leftResponse);
        var rightPressBlend = 1 - Math.Exp(-delta * rightResponse);
        _leftPressAmount +=
            (leftPressTarget - _leftPressAmount) * leftPressBlend;
        _rightPressAmount +=
            (rightPressTarget - _rightPressAmount) * rightPressBlend;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        RenderContent(drawingContext);
    }

    internal void RenderForBenchmark(DrawingContext drawingContext)
    {
        RenderContent(drawingContext);
    }

    private void RenderContent(DrawingContext drawingContext)
    {

        if (_settings.ShowDiagnostics)
        {
            DrawDiagnostics(drawingContext);
        }

        if (!_isVisible)
        {
            return;
        }

        var useStretch =
            _settings.VelocityStretchStrength > 0.001
            && _state != CursorState.Text;

        if (useStretch)
        {
            drawingContext.PushTransform(CreateAnchoredInertiaTransform());
        }

        var rightRotation = _settings.BaseStyle switch
        {
            CursorBaseStyle.CutArrow
                or CursorBaseStyle.AdaptiveArrow
                or CursorBaseStyle.WindowsArrow =>
                _rightPressAmount * 6,
            _ => 0
        };
        if (rightRotation > 0.01)
        {
            drawingContext.PushTransform(new RotateTransform(
                rightRotation,
                _position.X,
                _position.Y));
        }

        var pressScale = _settings.BaseStyle switch
        {
            CursorBaseStyle.Chevron when
                _state is CursorState.Arrow
                    or CursorState.Unknown => 1,
            CursorBaseStyle.CutArrow
                or CursorBaseStyle.AdaptiveArrow
                or CursorBaseStyle.WindowsArrow when
                _state is CursorState.Arrow
                    or CursorState.Unknown => 1,
            CursorBaseStyle.Chevron =>
                (1 - _leftPressAmount * 0.12)
                * (1 + _rightPressAmount * 0.04),
            CursorBaseStyle.Dot =>
                (1 - _leftPressAmount * 0.08)
                * (1 + _rightPressAmount * 0.05),
            _ =>
                (1 - _leftPressAmount * 0.08)
                * (1 + _rightPressAmount * 0.04)
        };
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

        if (rightRotation > 0.01)
        {
            drawingContext.Pop();
        }

        if (useStretch)
        {
            drawingContext.Pop();
        }
    }

    private void DrawTransitionState(
        DrawingContext context,
        CursorState state,
        double scale,
        double foldAmount = 0)
    {
        context.PushTransform(new ScaleTransform(
            _settings.CursorSize * scale,
            _settings.CursorSize * scale,
            _position.X,
            _position.Y));
        _stateFoldAmount = foldAmount;
        DrawState(context, state);
        _stateFoldAmount = 0;
        context.Pop();
    }

    private bool TryDrawSemanticTransition(
        DrawingContext context,
        CursorState from,
        CursorState to,
        double progress,
        double scale)
    {
        context.PushTransform(new ScaleTransform(
            _settings.CursorSize * scale,
            _settings.CursorSize * scale,
            _position.X,
            _position.Y));

        var handled = true;
        if (IsArrowState(from) && to == CursorState.Link)
        {
            DrawArrowLinkMorph(context, progress);
        }
        else if (from == CursorState.Link && IsArrowState(to))
        {
            DrawArrowLinkMorph(context, 1 - progress);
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
        if (_settings.BaseStyle == CursorBaseStyle.Dot)
        {
            var radius = Lerp(4, 8, linkAmount);
            DrawRing(context, radius);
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

        var arrowPoints = _settings.BaseStyle == CursorBaseStyle.WindowsArrow
            ? new[]
            {
                Offset(0, 0),
                Offset(0.5, 20),
                Offset(5, 15),
                Offset(8, 22),
                Offset(12, 20),
                Offset(9, 13),
                Offset(17, 13)
            }
            : new[]
            {
                Offset(1, 1),
                Offset(5, 18),
                Offset(9, 11),
                Offset(17, 10)
            };
        DrawFilledArrowLinkMorph(context, arrowPoints, linkAmount);
    }

    private void DrawChevronLinkMorph(
        DrawingContext context,
        double linkAmount)
    {
        const int samples = 40;
        var points = new Point[samples + 1];
        var arcAmount = SmoothStep(Math.Clamp(linkAmount / 0.55, 0, 1));
        var closeAmount = SmoothStep(Math.Clamp(
            (linkAmount - 0.55) / 0.45,
            0,
            1));
        var sweep = Lerp(242, 360, closeAmount);
        var start = 149 - (sweep - 242) * 0.5;

        for (var index = 0; index <= samples; index++)
        {
            var amount = index / (double)samples;
            var chevronPoint = amount <= 0.5
                ? Lerp(Offset(6, 16), Offset(1, 1), amount * 2)
                : Lerp(Offset(1, 1), Offset(14, 10), (amount - 0.5) * 2);
            var angle = (start + sweep * amount) * Math.PI / 180;
            var arcPoint = Offset(
                Math.Cos(angle) * 8,
                Math.Sin(angle) * 8);
            points[index] = Lerp(
                chevronPoint,
                arcPoint,
                arcAmount);
        }

        var geometry = CreatePolylineGeometry(
            points,
            isFilled: false,
            isClosed: false);
        DrawGlow(context, geometry);
        context.DrawGeometry(null, _outlinePen, geometry);
        context.DrawGeometry(null, _accentPen, geometry);
    }

    private void DrawFilledArrowLinkMorph(
        DrawingContext context,
        IReadOnlyList<Point> arrowPoints,
        double linkAmount)
    {
        const int samples = 48;
        var outlinePoints = new Point[samples];
        var firstOffset = arrowPoints[0] - _position;
        var startAngle = Math.Atan2(firstOffset.Y, firstOffset.X);
        for (var index = 0; index < samples; index++)
        {
            var amount = index / (double)samples;
            var arrowPoint = SamplePolygon(arrowPoints, amount);
            var angle = startAngle + amount * Math.PI * 2;
            var circlePoint = Offset(
                Math.Cos(angle) * 8,
                Math.Sin(angle) * 8);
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
            var fillPoints = outlinePoints
                .Select(point => Lerp(_position, point, fillScale))
                .ToArray();
            var fill = CreatePolylineGeometry(
                fillPoints,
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

    private static Point SamplePolygon(
        IReadOnlyList<Point> points,
        double amount)
    {
        var lengths = new double[points.Count];
        var perimeter = 0d;
        for (var index = 0; index < points.Count; index++)
        {
            var next = (index + 1) % points.Count;
            lengths[index] = (points[next] - points[index]).Length;
            perimeter += lengths[index];
        }

        var target = Math.Clamp(amount, 0, 0.999999) * perimeter;
        for (var index = 0; index < points.Count; index++)
        {
            if (target <= lengths[index])
            {
                var next = (index + 1) % points.Count;
                return Lerp(
                    points[index],
                    points[next],
                    lengths[index] <= 0 ? 0 : target / lengths[index]);
            }
            target -= lengths[index];
        }

        return points[0];
    }

    private static StreamGeometry CreatePolylineGeometry(
        IReadOnlyList<Point> points,
        bool isFilled,
        bool isClosed)
    {
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            shape.BeginFigure(points[0], isFilled, isClosed);
            for (var index = 1; index < points.Count; index++)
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
        DrawRing(context, 4);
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
        DrawCrosshairArms(context, crosshairAmount);
    }

    private void DrawDotForbiddenMorph(
        DrawingContext context,
        double forbiddenAmount)
    {
        var radius = Lerp(4, 9, forbiddenAmount);
        DrawRing(context, radius);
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
        DrawForbiddenSlash(context, forbiddenAmount);
    }

    private void DrawLinkCrosshairMorph(
        DrawingContext context,
        double crosshairAmount)
    {
        DrawRing(context, Lerp(8, 4, crosshairAmount));
        DrawCrosshairArms(context, crosshairAmount);
    }

    private void DrawLinkForbiddenMorph(
        DrawingContext context,
        double forbiddenAmount)
    {
        DrawRing(context, Lerp(8, 9, forbiddenAmount));
        DrawForbiddenSlash(context, forbiddenAmount);
    }

    private void DrawCrosshairForbiddenMorph(
        DrawingContext context,
        double forbiddenAmount)
    {
        DrawRing(context, Lerp(4, 9, forbiddenAmount));
        DrawCrosshairArms(context, 1 - forbiddenAmount);
        DrawForbiddenSlash(context, forbiddenAmount);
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
            Offset(17, -4),
            innerRadius: Lerp(1.5, 1.5, appStartingAmount),
            outerRadius: Lerp(1.8, 7, appStartingAmount),
            phaseDegrees: 35);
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
            Lerp(_position, Offset(17, -4), appStartingAmount),
            innerRadius: Lerp(2, 1.5, appStartingAmount),
            outerRadius: Lerp(11, 7, appStartingAmount),
            phaseDegrees: Lerp(0, 35, appStartingAmount));
    }

    private void DrawRing(DrawingContext context, double radius)
    {
        DrawEllipseGlow(context, radius, radius);
        context.DrawEllipse(
            null,
            _outlinePen,
            _position,
            radius,
            radius);
        context.DrawEllipse(
            null,
            _accentPen,
            _position,
            radius,
            radius);
    }

    private void DrawCrosshairArms(
        DrawingContext context,
        double amount)
    {
        var outer = Lerp(4, 10, amount);
        DrawLine(context, Offset(-outer, 0), Offset(-4, 0));
        DrawLine(context, Offset(4, 0), Offset(outer, 0));
        DrawLine(context, Offset(0, -outer), Offset(0, -4));
        DrawLine(context, Offset(0, 4), Offset(0, outer));
    }

    private void DrawForbiddenSlash(
        DrawingContext context,
        double amount)
    {
        var extent = 6 * amount;
        if (extent > 0.01)
        {
            DrawLine(
                context,
                Offset(-extent, -extent),
                Offset(extent, extent));
        }
    }

    private static bool IsArrowState(CursorState state) =>
        state is CursorState.Arrow or CursorState.UpArrow;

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
        var leftPress = _leftPressAmount * pressVisibility;
        var rightPress = _rightPressAmount * pressVisibility;
        leftOuter = Lerp(leftOuter, alignedTip, leftPress * 0.3);
        rightOuter = Lerp(rightOuter, alignedTip, rightPress * 0.3);

        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            shape.BeginFigure(leftOuter, false, false);
            shape.LineTo(alignedTip, true, false);
            shape.LineTo(rightOuter, true, false);
        }
        geometry.Freeze();
        if (_glowPen is not null)
        {
            context.DrawGeometry(null, _glowPen, geometry);
        }
        context.DrawGeometry(null, _outlinePen, geometry);
        context.DrawGeometry(null, _accentPen, geometry);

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
    }

    private void DrawCutArrow(DrawingContext context)
    {
        var morph = SmoothStep(_stateFoldAmount);
        var pressVisibility = 1 - morph;
        var compression = _leftPressAmount * pressVisibility;
        var rightPress = _rightPressAmount * pressVisibility;
        Point PressedOffset(double x, double y)
        {
            const double centerX = 8;
            const double centerY = 10;
            var pressScale = 1 - compression * 0.12;
            return Offset(
                centerX + (x - centerX) * pressScale,
                centerY + (y - centerY) * pressScale
                + compression * 0.8);
        }
        var points = new[]
        {
            Lerp(PressedOffset(1, 1), Offset(-0.8, -11), morph),
            Lerp(
                PressedOffset(5, 18),
                Offset(-0.8, 11),
                morph),
            Lerp(
                PressedOffset(9 + rightPress * 1.5, 11),
                Offset(0.8, 11),
                morph),
            Lerp(
                PressedOffset(17, 10 + rightPress * 1.5),
                Offset(0.8, -11),
                morph)
        };
        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            shape.BeginFigure(points[0], true, true);
            for (var index = 1; index < points.Length; index++)
            {
                shape.LineTo(points[index], true, false);
            }
        }

        geometry.Freeze();
        DrawGlow(context, geometry);
        context.DrawGeometry(null, _outlinePen, geometry);
        context.DrawGeometry(_accentBrush, null, geometry);
        if (_rightPressAmount * pressVisibility > 0.01)
        {
            context.PushOpacity(
                rightPress * 0.9);
            context.DrawGeometry(
                _rightPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
    }

    private void DrawDot(DrawingContext context)
    {
        if (_glowPen is not null)
        {
            context.DrawEllipse(null, _glowPen, _position, 5, 5);
        }

        var radius =
            4 - _leftPressAmount * 1.25 + _rightPressAmount * 0.75;
        var morph = SmoothStep(_stateFoldAmount);
        var radiusX = Lerp(radius, 0.8, morph);
        var radiusY = Lerp(radius, 11, morph);
        context.DrawEllipse(
            _accentBrush,
            _outlinePen,
            _position,
            radiusX,
            radiusY);
        if (_rightPressAmount * (1 - morph) > 0.01)
        {
            context.PushOpacity(
                _rightPressAmount * (1 - morph) * 0.9);
            context.DrawEllipse(
                _rightPressGradientBrush,
                null,
                _position,
                radiusX,
                radiusY);
            context.Pop();
        }
    }

    private void DrawWindowsArrow(DrawingContext context)
    {
        var morph = SmoothStep(_stateFoldAmount);
        var pressVisibility = 1 - morph;
        var compression = _leftPressAmount * pressVisibility;
        Point PressedOffset(double x, double y)
        {
            const double centerX = 8;
            const double centerY = 11;
            var pressScale = 1 - compression * 0.08;
            return Offset(
                centerX + (x - centerX) * pressScale,
                centerY + (y - centerY) * pressScale
                + compression * 1.2);
        }
        var points = new[]
        {
            Lerp(PressedOffset(0, 0), Offset(-0.8, -11), morph),
            Lerp(
                PressedOffset(0.5, 20),
                Offset(-0.8, 11),
                morph),
            Lerp(PressedOffset(5, 15), Offset(-0.3, 11), morph),
            Lerp(PressedOffset(8, 22), Offset(0, 11), morph),
            Lerp(PressedOffset(12, 20), Offset(0.8, 11), morph),
            Lerp(PressedOffset(9, 13), Offset(0.8, -11), morph),
            Lerp(PressedOffset(17, 13), Offset(0.3, -11), morph)
        };

        var geometry = new StreamGeometry();
        using (var shape = geometry.Open())
        {
            shape.BeginFigure(points[0], true, true);
            for (var index = 1; index < points.Length; index++)
            {
                shape.LineTo(points[index], true, false);
            }
        }

        geometry.Freeze();
        context.DrawGeometry(null, _outlinePen, geometry);
        context.DrawGeometry(_accentBrush, null, geometry);
        if (compression > 0.01)
        {
            context.PushOpacity(compression * 0.42);
            context.DrawGeometry(
                _leftPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
        if (_rightPressAmount * pressVisibility > 0.01)
        {
            context.PushOpacity(
                _rightPressAmount * pressVisibility * 0.92);
            context.DrawGeometry(
                _rightPressGradientBrush,
                null,
                geometry);
            context.Pop();
        }
    }

    private void DrawLink(DrawingContext context)
    {
        DrawEllipseGlow(context, 8, 8);
        context.DrawEllipse(null, _outlinePen, _position, 8, 8);
        context.DrawEllipse(null, _accentPen, _position, 8, 8);
    }

    private void DrawText(DrawingContext context)
    {
        DrawLine(context, Offset(0, -11), Offset(0, 11));
    }

    private void DrawCrosshair(DrawingContext context)
    {
        DrawEllipseGlow(context, 4, 4);
        context.DrawEllipse(null, _outlinePen, _position, 4, 4);
        context.DrawEllipse(null, _accentPen, _position, 4, 4);
        DrawLine(context, Offset(-10, 0), Offset(-4, 0));
        DrawLine(context, Offset(4, 0), Offset(10, 0));
        DrawLine(context, Offset(0, -10), Offset(0, -4));
        DrawLine(context, Offset(0, 4), Offset(0, 10));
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
            Offset(17, -4),
            innerRadius: 1.5,
            outerRadius: 7,
            phaseDegrees: 35);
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
        DrawLine(
            context,
            new Point(center.X, center.Y - halfLength),
            new Point(center.X, center.Y + halfLength));
        context.Pop();
    }

    private void DrawForbidden(DrawingContext context)
    {
        DrawEllipseGlow(context, 9, 9);
        context.DrawEllipse(null, _outlinePen, _position, 9, 9);
        context.DrawEllipse(null, _accentPen, _position, 9, 9);
        DrawLine(context, Offset(-6, -6), Offset(6, 6));
    }

    private void DrawMove(DrawingContext context)
    {
        DrawResize(context, 0);
        DrawResize(context, 90);
    }

    private void DrawResize(DrawingContext context, double angle)
    {
        context.PushTransform(new RotateTransform(angle, _position.X, _position.Y));
        DrawLine(context, Offset(-10, 0), Offset(10, 0));
        DrawLine(context, Offset(-10, 0), Offset(-6, -3));
        DrawLine(context, Offset(-10, 0), Offset(-6, 3));
        DrawLine(context, Offset(10, 0), Offset(6, -3));
        DrawLine(context, Offset(10, 0), Offset(6, 3));
        context.Pop();
    }

    private void DrawLine(DrawingContext context, Point from, Point to)
    {
        if (_glowPen is not null)
        {
            context.DrawLine(_glowPen, from, to);
        }

        context.DrawLine(_outlinePen, from, to);
        context.DrawLine(_accentPen, from, to);
    }

    private void DrawGlow(DrawingContext context, Geometry geometry)
    {
        if (_glowPen is not null)
        {
            context.DrawGeometry(null, _glowPen, geometry);
        }
    }

    private void DrawEllipseGlow(
        DrawingContext context,
        double radiusX,
        double radiusY)
    {
        if (_glowPen is not null)
        {
            context.DrawEllipse(
                null,
                _glowPen,
                _position,
                radiusX,
                radiusY);
        }
    }

    private Transform CreateAnchoredInertiaTransform()
    {
        var amount = _inertiaAmount.Length();
        var stretch =
            1 + _settings.VelocityStretchStrength * amount;
        if (stretch <= 1.001 || amount < 0.001)
        {
            return Transform.Identity;
        }

        var angle =
            Math.Atan2(_inertiaAmount.Y, _inertiaAmount.X)
            * 180 / Math.PI;
        var supportsAnchorSwing =
            _settings.BaseStyle != CursorBaseStyle.Dot
            && _state is CursorState.Arrow
                or CursorState.Unknown
                or CursorState.AppStarting;
        var maximumSwing =
            7 * Math.Sqrt(Math.Clamp(
                _settings.VelocityStretchStrength / 0.75,
                0,
                1));
        var anchorSwing = supportsAnchorSwing
            ? VisualInertia.ResolveAnchorSwingDegrees(
                _inertiaAmount,
                maximumSwing)
            : 0;
        var matrix = Matrix.Identity;
        // Every transform is composed around the live hotspot. The hotspot
        // therefore remains stationary while the cursor body stretches and
        // swings like a lightly damped mass attached to that anchor.
        matrix.Translate(-_position.X, -_position.Y);
        matrix.Rotate(-angle);
        matrix.Scale(
            stretch,
            Math.Max(0.74, 1 - (stretch - 1) * 0.42));
        matrix.Rotate(angle);
        matrix.Rotate(anchorSwing);
        matrix.Translate(_position.X, _position.Y);
        return new MatrixTransform(matrix);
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
            new Typeface("Segoe UI"),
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

    private void BuildResources()
    {
        _accentBrush = Freeze(new SolidColorBrush(_accent));
        _leftPressGradientBrush = Freeze(CreatePressGradient(
            new Point(0, 1),
            new Point(1, 0)));
        _rightPressGradientBrush = Freeze(CreatePressGradient(
            new Point(0, 0),
            new Point(1, 1)));
        _accentPen = Freeze(new Pen(
            _accentBrush,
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
        _outlinePen = Freeze(new Pen(
            new SolidColorBrush(Color.FromArgb(225, 10, 15, 20)),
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

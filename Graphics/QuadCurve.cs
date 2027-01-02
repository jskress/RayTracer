using RayTracer.Extensions;

namespace RayTracer.Graphics;

/// <summary>
/// This class provides a representation of a quadratic Bézier curve, providing the common
/// math we need.
/// </summary>
internal class QuadCurve : IPathSegment
{
    private static readonly double[] Empty = [];

    /// <summary>
    /// This property exposes the points that define this segment.
    /// </summary>
    public TwoDPoint[] Points => [_start, _control, _end];

    private TwoDPoint _start;
    private TwoDPoint _control;
    private TwoDPoint _end;
    private double _aX;
    private double _aY;
    private double _bX;
    private double _bY;

    internal QuadCurve(TwoDPoint start, TwoDPoint control, TwoDPoint end)
    {
        SetPoints(start, control, end);
    }

    /// <summary>
    /// This method is used to set up our coefficients based on the given control points.
    /// </summary>
    /// <param name="start">The point at which the curve starts.</param>
    /// <param name="control">The first control point for the curve.</param>
    /// <param name="end">The point at which the curve ends.</param>
    private void SetPoints(TwoDPoint start, TwoDPoint control, TwoDPoint end)
    {
        _start = start;
        _control = control;
        _end = end;

        _aX = _start.X - 2 * control.X + end.X;
        _aY = _start.Y - 2 * control.Y + end.Y;
        _bX = _start.X - control.X;
        _bY = _start.Y - control.Y;
    }

    /// <summary>
    /// This method is used to reverse the direction of this path segment.
    /// </summary>
    public void Reverse()
    {
        SetPoints(_end, _control, _start);
    }

    /// <summary>
    /// This method is used to locate the intersection points, if any, where the given ray
    /// intersects this curve.
    /// </summary>
    /// <param name="ray">The ray to test.</param>
    /// <returns>An array of the intersection data.
    /// If the ray doesn't intersect the curve, the enumerable must be empty.</returns>
    public IEnumerable<TwoDIntersection> GetIntersections(TwoDRay ray)
    {
        TwoDPoint point = ray.Origin + ray.Direction;
        TwoDPoint lineA = new TwoDPoint(ray.Origin.X, ray.Origin.Y);
        TwoDPoint lineB = new TwoDPoint(point.X, point.Y);
        double a;
        double b;
        double c;

        if (lineA.X.Near(lineB.X))
        {
            a = _aX;
            b = -2 * _bX;
            c = _start.X - lineA.X;
        }
        else if (lineA.Y.Near(lineB.Y))
        {
            a = _aY;
            b = -2 * _bY;
            c = _start.Y - lineA.Y;
        }
        else
        {
            double k = (lineA.Y - lineB.Y) / (lineB.X - lineA.X);

            a = k * _aX + _aY;
            b = -2 * (k * _bX + _bY);
            c = k * (_start.X - lineA.X) + _start.Y - lineA.Y;
        }

        return Evaluate(a, b, c)
            .Select(t => new TwoDIntersection
            {
                Distance = t,
                Point = GetPoint(t),
                TwoDNormal = NormalAt(t)
            });
    }

    /// <summary>
    /// This method counts how many times this curve crosses the horizontal line through the given
    /// point, strictly to its right.  See <see cref="IPathSegment.CountCrossingsToTheRight"/> for
    /// what the count is for and why the straddle test comes first.
    /// <para>
    /// A horizontal test line is the case <see cref="GetIntersections"/> handles by solving the
    /// curve's Y equation against the line's own Y, so that is what is solved here -- the same
    /// coefficients, in the same order -- with the roots landing in a span rather than an array,
    /// and only each root's X computed rather than a whole intersection assembled around it.
    /// </para>
    /// </summary>
    /// <param name="point">The point whose horizontal line is to be crossed.</param>
    /// <returns>The number of crossings strictly to the right of the point.</returns>
    public int CountCrossingsToTheRight(TwoDPoint point)
    {
        bool startAbove = _start.Y > point.Y;

        // The curve stays within the hull of its defining points, so if they all sit on one side
        // of the test line, it cannot reach it.
        if (startAbove == _control.Y > point.Y && startAbove == _end.Y > point.Y)
            return 0;

        // Nor can it cross to the right of a place that they all lie to the left of.
        if (_start.X < point.X && _control.X < point.X && _end.X < point.X)
            return 0;

        Span<double> roots = stackalloc double[2];
        int count = Solve(_aY, -2 * _bY, _start.Y - point.Y, roots);
        int crossings = 0;

        for (int index = 0; index < count; index++)
        {
            if (GetX(roots[index]) > point.X)
                crossings++;
        }

        return crossings;
    }

    /// <summary>
    /// This method determines just the X coordinate of the point at the given distance along the
    /// curve, being <see cref="GetPoint"/>'s X worked out on its own so that a caller who wants
    /// nothing else need not have a point built to carry it.
    /// </summary>
    /// <param name="t">The distance along the curve to get the X coordinate for.</param>
    /// <returns>The X coordinate at the given distance.</returns>
    private double GetX(double t)
    {
        double iT = 1 - t;
        double iT2 = iT * iT;
        double iTt2 = 2 * iT * t;
        double t2 = t * t;

        return iT2 * _start.X + iTt2 * _control.X + t2 * _end.X;
    }

    /// <summary>
    /// This method is used to determine the point for a given distance along our curve.
    /// It is assumed that <c>t</c> is in the [0, 1] interval.
    /// </summary>
    /// <param name="t">The distance along the curve to get the point for.</param>
    /// <returns>The point at the given distance.</returns>
    public TwoDPoint GetPoint(double t)
    {
        double iT = 1 - t;
        double iT2 = iT * iT;
        double iTt2 = 2 * iT * t;
        double t2 = t * t;
        double x = iT2 * _start.X + iTt2 * _control.X + t2 * _end.X;
        double y = iT2 * _start.Y + iTt2 * _control.Y + t2 * _end.Y;

        return new TwoDPoint(x, y);
    }

    /// <summary>
    /// This method is used to determine the normal vector for the given distance along
    /// the curve.
    /// </summary>
    /// <param name="t">The distance along the curve where we want the normal.</param>
    /// <returns>The normal at the given distance.</returns>
    private TwoDVector NormalAt(double t)
    {
        TwoDPoint derivative = GetDerivative(t);
        double q = Math.Sqrt(derivative.X * derivative.X + derivative.Y * derivative.Y);
        // Invert so the normal points the right way.
        double dx = derivative.Y / q;
        double dy = -derivative.X / q;

        return new TwoDVector(dx, dy);
    }

    /// <summary>
    /// This is a helper method to calculate the derivative at the indicated point on our
    /// curve.
    /// </summary>
    /// <param name="t">The time value that determines the point on our curve.</param>
    /// <returns>The derivative at that point.</returns>
    private TwoDPoint GetDerivative(double t)
    {
        double d1X = 2 * (_control.X - _start.X);
        double d1Y = 2 * (_control.Y - _start.Y);
        double d2X = 2 * (_end.X - _control.X);
        double d2Y = 2 * (_end.Y - _control.Y);
        double x = (1 - t) * d1X + t * d2X;
        double y = (1 - t) * d1Y + t * d2Y;

        return new TwoDPoint(x, y);
    }

    /// <summary>
    /// This method is used to evaluate the given coefficients of a quadratic equation.
    /// </summary>
    /// <param name="a">The <c>a</c> coefficient to evaluate.</param>
    /// <param name="b">The <c>a</c> coefficient to evaluate.</param>
    /// <param name="c">The <c>c</c> coefficient to evaluate.</param>
    /// <returns>The array of solutions to the given coefficients.</returns>
    private static double[] Evaluate(double a, double b, double c)
    {
        Span<double> roots = stackalloc double[2];

        return Solve(a, b, c, roots) switch
        {
            0 => Empty,
            1 => [roots[0]],
            _ => [roots[0], roots[1]]
        };
    }

    /// <summary>
    /// This method solves the curve's quadratic for the given coefficients, writing whatever
    /// roots it finds into the span provided (which must hold at least two) and returning how
    /// many there were.  It carries the actual solve, so that a caller wanting nothing but the
    /// roots need not have an array built to hand them over in.
    /// </summary>
    /// <param name="a">The coefficient of the squared term.</param>
    /// <param name="b">The coefficient of the linear term.</param>
    /// <param name="c">The constant term.</param>
    /// <param name="roots">The span to write the roots into.</param>
    /// <returns>The number of roots written.</returns>
    private static int Solve(double a, double b, double c, Span<double> roots)
    {
        // When a is (near) zero, the "quadratic" a*t^2 + b*t + c = 0 is actually linear --
        // an entirely ordinary case (e.g. a curve whose Y coordinate happens to vary
        // linearly in t even though its X doesn't makes a=0 for the Y equation), not a
        // contrived edge case, so it needs its own solve rather than being fed through the
        // quadratic formula below, which would divide by zero.
        if (a.Near(0))
        {
            if (b.Near(0))
                return 0;

            double linearT = Clip(-c / b);

            if (double.IsNaN(linearT))
                return 0;

            roots[0] = linearT;

            return 1;
        }

        double discriminant = b * b - 4 * a * c;

        if (discriminant < 0)
            return 0;

        double t0;
        double t1 = double.NaN;

        a *= 2;
        b = -b;

        if (discriminant == 0)
            t0 = Clip(b / a);
        else
        {
            discriminant = Math.Sqrt(discriminant);

            t0 = Clip((b - discriminant) / a);
            t1 = Clip((b + discriminant) / a);

            if (!double.IsNaN(t0) && !double.IsNaN(t1) && t0.Near(t1))
                t1 = double.NaN;

            if (double.IsNaN(t0) && !double.IsNaN(t1))
                (t0, t1) = (t1, t0);
        }

        if (double.IsNaN(t0))
            return 0;

        roots[0] = t0;

        if (double.IsNaN(t1))
            return 1;

        roots[1] = t1;

        return 2;
    }

    /// <summary>
    /// This method is used to clip the given value to the [0, 1] interval.  If the value
    ///  is outside the interval, then <c>NaN</c> is returned.
    /// </summary>
    /// <param name="value">The value to clip.</param>
    /// <returns>The clipped value.</returns>
    private static double Clip(double value)
    {
        return value is < 0 or > 1 ? double.NaN : value;
    }
}

using System.Globalization;

namespace OneUI.Canvas;

/// <summary>
/// A path that is built once and drawn many times: the canvas <c>Path2D</c>. It records the same path operations a context's default path does
/// (<see cref="CanvasOp.MoveTo"/> to <see cref="CanvasOp.RoundRect"/>), so a backend replays them unchanged. Not thread safe.
/// </summary>
public sealed class CanvasPath
{
    private readonly List<CanvasCommand> _segments = [];
    private CanvasPath? _snapshot;
    private bool _frozen;

    /// <summary>Creates an empty path.</summary>
    public CanvasPath()
    {
    }

    /// <summary>Creates a copy of another path.</summary>
    /// <param name="other">The path to copy.</param>
    public CanvasPath(CanvasPath other)
    {
        ArgumentNullException.ThrowIfNull(other);
        _segments.AddRange(other._segments);
    }

    /// <summary>
    /// Creates a path from SVG path data (<c>new Path2D("M 10 10 h 80 v 80 z")</c>). Like the browser's, it keeps everything before the first
    /// error and ignores the rest; use <see cref="TryParse"/> to learn whether the whole string was valid.
    /// </summary>
    /// <param name="svgPathData">The <c>d</c> attribute grammar of SVG 2 (§9.3).</param>
    public CanvasPath(string svgPathData)
    {
        ArgumentNullException.ThrowIfNull(svgPathData);
        SvgPathParser.Parse(svgPathData, _segments);
    }

    /// <summary>The recorded operations, in order.</summary>
    public IReadOnlyList<CanvasCommand> Segments => _segments;

    /// <summary>Whether nothing has been added.</summary>
    public bool IsEmpty => _segments.Count == 0;

    /// <summary>Parses SVG path data strictly.</summary>
    /// <param name="svgPathData">The path data.</param>
    /// <param name="path">The path built from the valid prefix (empty when the first command is wrong).</param>
    /// <returns>True when the whole string was valid.</returns>
    public static bool TryParse(string svgPathData, out CanvasPath path)
    {
        ArgumentNullException.ThrowIfNull(svgPathData);
        path = new CanvasPath();
        return SvgPathParser.Parse(svgPathData, path._segments);
    }

    /// <summary>Closes the current subpath (<c>closePath</c>).</summary>
    public void ClosePath() => Add(new CanvasCommand(CanvasOp.ClosePath));

    /// <summary>Starts a subpath at a point (<c>moveTo</c>). Non-finite numbers are ignored, as in the specification.</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void MoveTo(double x, double y) => AddFinite(new CanvasCommand(CanvasOp.MoveTo, x, y));

    /// <summary>Adds a straight line to a point (<c>lineTo</c>); starts a subpath there when there is none.</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    public void LineTo(double x, double y) => AddFinite(new CanvasCommand(CanvasOp.LineTo, x, y));

    /// <summary>Adds a cubic Bézier curve (<c>bezierCurveTo</c>).</summary>
    /// <param name="cp1x">First control point x.</param>
    /// <param name="cp1y">First control point y.</param>
    /// <param name="cp2x">Second control point x.</param>
    /// <param name="cp2y">Second control point y.</param>
    /// <param name="x">End x.</param>
    /// <param name="y">End y.</param>
    public void BezierCurveTo(double cp1x, double cp1y, double cp2x, double cp2y, double x, double y) =>
        AddFinite(new CanvasCommand(CanvasOp.BezierCurveTo, cp1x, cp1y, cp2x, cp2y, x, y));

    /// <summary>Adds a quadratic Bézier curve (<c>quadraticCurveTo</c>).</summary>
    /// <param name="cpx">Control point x.</param>
    /// <param name="cpy">Control point y.</param>
    /// <param name="x">End x.</param>
    /// <param name="y">End y.</param>
    public void QuadraticCurveTo(double cpx, double cpy, double x, double y) => AddFinite(new CanvasCommand(CanvasOp.QuadraticCurveTo, cpx, cpy, x, y));

    /// <summary>Adds a circular arc (<c>arc</c>), joined to the current point by a line when there is one.</summary>
    /// <param name="x">Centre x.</param>
    /// <param name="y">Centre y.</param>
    /// <param name="radius">The radius; not negative.</param>
    /// <param name="startAngle">Start angle in radians, measured clockwise from the positive x axis.</param>
    /// <param name="endAngle">End angle in radians.</param>
    /// <param name="counterclockwise">Whether to go counterclockwise.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative (<c>IndexSizeError</c> in the specification).</exception>
    public void Arc(double x, double y, double radius, double startAngle, double endAngle, bool counterclockwise = false)
    {
        NonNegative(radius, nameof(radius));
        AddFinite(new CanvasCommand(CanvasOp.Arc, x, y, radius, startAngle, endAngle, counterclockwise ? 1 : 0));
    }

    /// <summary>Adds an arc of a circle tangent to two lines (<c>arcTo</c>).</summary>
    /// <param name="x1">The corner x.</param>
    /// <param name="y1">The corner y.</param>
    /// <param name="x2">The second point's x.</param>
    /// <param name="y2">The second point's y.</param>
    /// <param name="radius">The radius; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative.</exception>
    public void ArcTo(double x1, double y1, double x2, double y2, double radius)
    {
        NonNegative(radius, nameof(radius));
        AddFinite(new CanvasCommand(CanvasOp.ArcTo, x1, y1, x2, y2, radius));
    }

    /// <summary>Adds an elliptical arc (<c>ellipse</c>).</summary>
    /// <param name="x">Centre x.</param>
    /// <param name="y">Centre y.</param>
    /// <param name="radiusX">Horizontal radius; not negative.</param>
    /// <param name="radiusY">Vertical radius; not negative.</param>
    /// <param name="rotation">Rotation of the ellipse in radians.</param>
    /// <param name="startAngle">Start angle in radians.</param>
    /// <param name="endAngle">End angle in radians.</param>
    /// <param name="counterclockwise">Whether to go counterclockwise.</param>
    /// <exception cref="ArgumentOutOfRangeException">A radius is negative.</exception>
    public void Ellipse(double x, double y, double radiusX, double radiusY, double rotation, double startAngle, double endAngle, bool counterclockwise = false)
    {
        NonNegative(radiusX, nameof(radiusX));
        NonNegative(radiusY, nameof(radiusY));
        AddFinite(new CanvasCommand(CanvasOp.Ellipse, Numbers: [x, y, radiusX, radiusY, rotation, startAngle, endAngle, counterclockwise ? 1 : 0]));
    }

    /// <summary>Adds a closed rectangle subpath (<c>rect</c>).</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    public void Rect(double x, double y, double width, double height) => AddFinite(new CanvasCommand(CanvasOp.Rect, x, y, width, height));

    /// <summary>Adds a closed rectangle with the same elliptical-free corner radius on every corner (<c>roundRect</c>).</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    /// <param name="radius">The corner radius; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radius"/> is negative.</exception>
    public void RoundRect(double x, double y, double width, double height, double radius) => RoundRect(x, y, width, height, [radius]);

    /// <summary>Adds a closed rectangle with its own corner radii (<c>roundRect</c>); the list follows CSS <c>border-radius</c>.</summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    /// <param name="radii">One to four radii: all corners; top-left and bottom-right then top-right and bottom-left; top-left, then top-right and bottom-left, then bottom-right; or each corner clockwise from the top-left.</param>
    /// <exception cref="ArgumentOutOfRangeException">A radius is negative, or the list has no or more than four entries.</exception>
    public void RoundRect(double x, double y, double width, double height, params double[] radii)
    {
        ArgumentNullException.ThrowIfNull(radii);
        if (radii.Length is 0 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(radii), "roundRect takes one to four radii.");
        }

        foreach (double r in radii)
        {
            if (r < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radii), "A corner radius cannot be negative.");
            }
        }

        if (Array.Exists(radii, r => !double.IsFinite(r)))
        {
            return;
        }

        var points = new CanvasCornerRadius[radii.Length];
        for (int i = 0; i < radii.Length; i++)
        {
            points[i] = new CanvasCornerRadius(radii[i], radii[i]);
        }

        RoundRect(x, y, width, height, points);
    }

    /// <summary>
    /// Adds a closed rounded rectangle whose corners are elliptical, as <c>roundRect</c> does when its radii are <c>DOMPointInit</c> values
    /// (<c>{ x, y }</c>: the horizontal and vertical radius of the corner). The list forms are those of
    /// <see cref="RoundRect(double, double, double, double, double[])"/>.
    /// </summary>
    /// <param name="x">Left.</param>
    /// <param name="y">Top.</param>
    /// <param name="width">Width; may be negative.</param>
    /// <param name="height">Height; may be negative.</param>
    /// <param name="radii">One to four corner radii.</param>
    /// <exception cref="ArgumentOutOfRangeException">A radius component is negative, or the list has no or more than four entries.</exception>
    public void RoundRect(double x, double y, double width, double height, CanvasCornerRadius[] radii)
    {
        ArgumentNullException.ThrowIfNull(radii);
        if (radii.Length is 0 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(radii), "roundRect takes one to four radii.");
        }

        foreach (CanvasCornerRadius r in radii)
        {
            if (r.X < 0 || r.Y < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(radii), "A corner radius cannot be negative.");
            }
        }

        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(width) || !double.IsFinite(height) || Array.Exists(radii, r => !double.IsFinite(r.X) || !double.IsFinite(r.Y)))
        {
            return;
        }

        // Corner order of the specification: upper-left, upper-right, lower-right, lower-left.
        CanvasCornerRadius ul = radii[0];
        CanvasCornerRadius ur = radii.Length switch { 1 => radii[0], _ => radii[1] };
        CanvasCornerRadius lr = radii.Length switch { 1 => radii[0], 2 => radii[0], _ => radii[2] };
        CanvasCornerRadius ll = radii.Length switch { 1 => radii[0], 2 => radii[1], 3 => radii[1], _ => radii[3] };

        // A negative width or height flips the rectangle (roundRect step: normalise), so the radii keep their corners.
        double w = Math.Abs(width);
        double h = Math.Abs(height);
        double left = width < 0 ? x + width : x;
        double top = height < 0 ? y + height : y;
        if (width < 0)
        {
            (ul, ur, ll, lr) = (ur, ul, lr, ll);
        }

        if (height < 0)
        {
            (ul, ll, ur, lr) = (ll, ul, lr, ur);
        }

        // Horizontal radii must fit the width and vertical radii the height; one factor scales them all (CSS Backgrounds 3, 5.5).
        double scale = 1;
        Fit(ul.X + ur.X, w, ref scale);
        Fit(ll.X + lr.X, w, ref scale);
        Fit(ul.Y + ll.Y, h, ref scale);
        Fit(ur.Y + lr.Y, h, ref scale);
        Add(new CanvasCommand(CanvasOp.RoundRect, left, top, w, h, Numbers: [ul.X * scale, ul.Y * scale, ur.X * scale, ur.Y * scale, lr.X * scale, lr.Y * scale, ll.X * scale, ll.Y * scale]));
    }

    /// <summary>Adds another path's subpaths, transformed (<c>addPath</c>).</summary>
    /// <param name="path">The path to add.</param>
    /// <param name="transform">A transform applied to it, or <see langword="null"/> for none.</param>
    /// <exception cref="InvalidOperationException">The transform is not finite (the specification ignores the call; this reports it).</exception>
    public void AddPath(CanvasPath path, CanvasMatrix? transform = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        CanvasMatrix m = transform ?? CanvasMatrix.Identity;
        if (!m.IsFinite)
        {
            throw new InvalidOperationException("The transform is not finite.");
        }

        CanvasCommand[] copy = [.. path._segments];
        CheckMutable();
        if (m == CanvasMatrix.Identity)
        {
            _segments.AddRange(copy);
        }
        else
        {
            // Arcs and rectangles are not closed under a general transform in their own form, so the copy is written as lines and cubics.
            foreach (Prim p in PathGeometry.Lower(copy, null, m))
            {
                _segments.Add(p.Kind switch
                {
                    PrimKind.Move => new CanvasCommand(CanvasOp.MoveTo, p.X1, p.Y1),
                    PrimKind.Line => new CanvasCommand(CanvasOp.LineTo, p.X1, p.Y1),
                    PrimKind.Cubic => new CanvasCommand(CanvasOp.BezierCurveTo, p.X1, p.Y1, p.X2, p.Y2, p.X3, p.Y3),
                    _ => new CanvasCommand(CanvasOp.ClosePath),
                });
            }
        }

        _snapshot = null;
    }

    /// <summary>Whether a point is inside the filled path (<c>isPointInPath</c> of a context with the identity transform).</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <param name="rule">The fill rule.</param>
    /// <returns>True when inside.</returns>
    public bool Contains(double x, double y, CanvasFillRule rule = CanvasFillRule.NonZero) =>
        PathGeometry.Contains(PathGeometry.Flatten(_segments, null, CanvasMatrix.Identity), x, y, rule);

    internal CanvasPath Snapshot()
    {
        if (_frozen)
        {
            return this;
        }

        return _snapshot ??= new CanvasPath(this) { _frozen = true };
    }

    internal void AppendRaw(CanvasCommand c) => _segments.Add(c);

    private void CheckMutable()
    {
        if (_frozen)
        {
            throw new InvalidOperationException("This path is the copy a drawing call recorded; make a new CanvasPath to change it.");
        }
    }

    private void Add(CanvasCommand c)
    {
        CheckMutable();
        _segments.Add(c);
        _snapshot = null;
    }

    private void AddFinite(CanvasCommand c)
    {
        if (!double.IsFinite(c.A) || !double.IsFinite(c.B) || !double.IsFinite(c.C) || !double.IsFinite(c.D) || !double.IsFinite(c.E) || !double.IsFinite(c.F))
        {
            return;
        }

        if (c.Numbers is { } n)
        {
            foreach (double d in n)
            {
                if (!double.IsFinite(d))
                {
                    return;
                }
            }
        }

        Add(c);
    }

    private static void NonNegative(double value, string name)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(name, "A radius cannot be negative.");
        }
    }

    private static void Fit(double sum, double side, ref double scale)
    {
        if (sum > side && sum > 0)
        {
            scale = Math.Min(scale, side / sum);
        }
    }
}

namespace OneUI.Canvas;

internal enum PrimKind : byte
{
    Move,
    Line,
    Cubic,
    Close,
}

internal readonly record struct Prim(PrimKind Kind, double X1 = 0, double Y1 = 0, double X2 = 0, double Y2 = 0, double X3 = 0, double Y3 = 0);

internal sealed class Poly
{
    public List<(double X, double Y)> Points { get; } = [];

    public bool Closed { get; set; }
}

/// <summary>Turns recorded path operations into straight and cubic primitives (the geometry behind <c>isPointInPath</c> and transformed <c>addPath</c>).</summary>
internal static class PathGeometry
{
    private const double TwoPi = Math.PI * 2;

    /// <summary>
    /// Interprets path operations with the "ensure there is a subpath" and "new subpath after close" rules of the HTML Standard (§4.12.5.1.8),
    /// lowering arcs, rectangles and rounded rectangles to cubics. Each operation's points are mapped by the matrix in force when it was added.
    /// </summary>
    public static List<Prim> Lower(IReadOnlyList<CanvasCommand> commands, IReadOnlyList<CanvasMatrix>? matrices, CanvasMatrix fallback)
    {
        var output = new List<Prim>();
        bool has = false;
        bool afterClose = false;
        double cx = 0, cy = 0, sx = 0, sy = 0;

        for (int i = 0; i < commands.Count; i++)
        {
            CanvasCommand c = commands[i];
            CanvasMatrix m = matrices is null ? fallback : matrices[i];
            void Move(double x, double y)
            {
                (double px, double py) = m.Transform(x, y);
                output.Add(new Prim(PrimKind.Move, px, py));
                has = true;
                afterClose = false;
                cx = sx = x;
                cy = sy = y;
            }

            void Line(double x, double y)
            {
                (double px, double py) = m.Transform(x, y);
                output.Add(new Prim(PrimKind.Line, px, py));
                cx = x;
                cy = y;
            }

            void Cubic(double x1, double y1, double x2, double y2, double x, double y)
            {
                (double a, double b) = m.Transform(x1, y1);
                (double cc, double d) = m.Transform(x2, y2);
                (double e, double f) = m.Transform(x, y);
                output.Add(new Prim(PrimKind.Cubic, a, b, cc, d, e, f));
                cx = x;
                cy = y;
            }

            void Ensure(double x, double y)
            {
                if (afterClose)
                {
                    Move(sx, sy);
                }
                else if (!has)
                {
                    Move(x, y);
                }
            }

            switch (c.Op)
            {
                case CanvasOp.MoveTo:
                    Move(c.A, c.B);
                    break;
                case CanvasOp.LineTo:
                    if (!has)
                    {
                        Move(c.A, c.B);
                    }
                    else
                    {
                        Ensure(c.A, c.B);
                        Line(c.A, c.B);
                    }

                    break;
                case CanvasOp.QuadraticCurveTo:
                    Ensure(c.A, c.B);
                    Cubic(cx + 2.0 / 3 * (c.A - cx), cy + 2.0 / 3 * (c.B - cy), c.C + 2.0 / 3 * (c.A - c.C), c.D + 2.0 / 3 * (c.B - c.D), c.C, c.D);
                    break;
                case CanvasOp.BezierCurveTo:
                    Ensure(c.A, c.B);
                    Cubic(c.A, c.B, c.C, c.D, c.E, c.F);
                    break;
                case CanvasOp.Arc:
                    Arc(c.A, c.B, c.C, c.C, 0, c.D, c.E, c.F != 0);
                    break;
                case CanvasOp.Ellipse:
                    {
                        double[] n = c.Numbers!;
                        Arc(n[0], n[1], n[2], n[3], n[4], n[5], n[6], n[7] != 0);
                        break;
                    }

                case CanvasOp.ArcTo:
                    ArcTo(c.A, c.B, c.C, c.D, c.E);
                    break;
                case CanvasOp.Rect:
                    Move(c.A, c.B);
                    Line(c.A + c.C, c.B);
                    Line(c.A + c.C, c.B + c.D);
                    Line(c.A, c.B + c.D);
                    output.Add(new Prim(PrimKind.Close));
                    Move(c.A, c.B);
                    break;
                case CanvasOp.RoundRect:
                    RoundRect(c);
                    break;
                case CanvasOp.ClosePath:
                    if (has)
                    {
                        output.Add(new Prim(PrimKind.Close));
                        cx = sx;
                        cy = sy;
                        afterClose = true;
                    }

                    break;
            }

            // Arc work shares the closure state, so it lives in local functions below.
            void Arc(double x, double y, double rx, double ry, double rot, double start, double end, bool ccw)
            {
                double sweep = Sweep(start, end, ccw);
                (double ax, double ay) = EllipsePoint(x, y, rx, ry, rot, start);
                if (has)
                {
                    Ensure(ax, ay);
                    Line(ax, ay);
                }
                else
                {
                    Move(ax, ay);
                }

                EllipseCubics(x, y, rx, ry, rot, start, sweep, Cubic);
                (cx, cy) = EllipsePoint(x, y, rx, ry, rot, start + sweep);
            }

            void ArcTo(double x1, double y1, double x2, double y2, double r)
            {
                if (!has)
                {
                    Move(x1, y1);
                    return;
                }

                Ensure(x1, y1);
                double v1x = cx - x1, v1y = cy - y1, v2x = x2 - x1, v2y = y2 - y1;
                double l1 = Math.Sqrt(v1x * v1x + v1y * v1y), l2 = Math.Sqrt(v2x * v2x + v2y * v2y);
                if (l1 == 0 || l2 == 0 || r == 0)
                {
                    Line(x1, y1);
                    return;
                }

                double u1x = v1x / l1, u1y = v1y / l1, u2x = v2x / l2, u2y = v2y / l2;
                double cross = u1x * u2y - u1y * u2x;
                double dot = Math.Clamp(u1x * u2x + u1y * u2y, -1, 1);
                if (Math.Abs(cross) < 1e-12)
                {
                    Line(x1, y1);
                    return;
                }

                double theta = Math.Acos(dot);
                double d = r / Math.Tan(theta / 2);
                double bx = u1x + u2x, by = u1y + u2y;
                double bl = Math.Sqrt(bx * bx + by * by);
                double cd = r / Math.Sin(theta / 2);
                double ox = x1 + bx / bl * cd, oy = y1 + by / bl * cd;
                double t1x = x1 + u1x * d, t1y = y1 + u1y * d, t2x = x1 + u2x * d, t2y = y1 + u2y * d;
                double a1 = Math.Atan2(t1y - oy, t1x - ox), a2 = Math.Atan2(t2y - oy, t2x - ox);
                double sw = a2 - a1;
                while (sw > Math.PI)
                {
                    sw -= TwoPi;
                }

                while (sw < -Math.PI)
                {
                    sw += TwoPi;
                }

                Line(t1x, t1y);
                EllipseCubics(ox, oy, r, r, 0, a1, sw, Cubic);
                cx = t2x;
                cy = t2y;
            }

            void RoundRect(CanvasCommand rc)
            {
                double x = rc.A, y = rc.B, w = rc.C, h = rc.D;
                double[] r = rc.Numbers!;
                double ulx = r[0], uly = r[1], urx = r[2], ury = r[3], lrx = r[4], lry = r[5], llx = r[6], lly = r[7];
                Move(x + ulx, y);
                Line(x + w - urx, y);
                EllipseCubics(x + w - urx, y + ury, urx, ury, 0, -Math.PI / 2, Math.PI / 2, Cubic);
                Line(x + w, y + h - lry);
                EllipseCubics(x + w - lrx, y + h - lry, lrx, lry, 0, 0, Math.PI / 2, Cubic);
                Line(x + llx, y + h);
                EllipseCubics(x + llx, y + h - lly, llx, lly, 0, Math.PI / 2, Math.PI / 2, Cubic);
                Line(x, y + uly);
                EllipseCubics(x + ulx, y + uly, ulx, uly, 0, Math.PI, Math.PI / 2, Cubic);
                output.Add(new Prim(PrimKind.Close));
                Move(x, y);
            }
        }

        return output;
    }

    /// <summary>The sweep of an arc from <paramref name="start"/> to <paramref name="end"/>, as the specification normalises it (a full circle at most).</summary>
    public static double Sweep(double start, double end, bool ccw)
    {
        if (!ccw)
        {
            if (end - start >= TwoPi)
            {
                return TwoPi;
            }

            double s = (end - start) % TwoPi;
            return s < 0 ? s + TwoPi : s;
        }

        if (start - end >= TwoPi)
        {
            return -TwoPi;
        }

        double t = (start - end) % TwoPi;
        return -(t < 0 ? t + TwoPi : t);
    }

    public static (double X, double Y) EllipsePoint(double cx, double cy, double rx, double ry, double rot, double t)
    {
        double px = rx * Math.Cos(t), py = ry * Math.Sin(t);
        double cr = Math.Cos(rot), sr = Math.Sin(rot);
        return (cx + px * cr - py * sr, cy + px * sr + py * cr);
    }

    private static void EllipseCubics(double cx, double cy, double rx, double ry, double rot, double start, double sweep, Action<double, double, double, double, double, double> cubic)
    {
        if (sweep == 0 || (rx == 0 && ry == 0))
        {
            return;
        }

        int parts = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9));
        double step = sweep / parts;
        double k = 4.0 / 3 * Math.Tan(step / 4);
        double cr = Math.Cos(rot), sr = Math.Sin(rot);
        for (int i = 0; i < parts; i++)
        {
            double t0 = start + i * step, t1 = t0 + step;
            (double x0, double y0) = EllipsePoint(cx, cy, rx, ry, rot, t0);
            (double x3, double y3) = EllipsePoint(cx, cy, rx, ry, rot, t1);
            // Derivative of the ellipse at t, rotated.
            double d0x = -rx * Math.Sin(t0), d0y = ry * Math.Cos(t0), d1x = -rx * Math.Sin(t1), d1y = ry * Math.Cos(t1);
            double r0x = d0x * cr - d0y * sr, r0y = d0x * sr + d0y * cr, r1x = d1x * cr - d1y * sr, r1y = d1x * sr + d1y * cr;
            cubic(x0 + k * r0x, y0 + k * r0y, x3 - k * r1x, y3 - k * r1y, x3, y3);
        }
    }

    public static List<Poly> Flatten(IReadOnlyList<CanvasCommand> commands, IReadOnlyList<CanvasMatrix>? matrices, CanvasMatrix fallback)
    {
        var polys = new List<Poly>();
        Poly? cur = null;
        (double X, double Y) last = default;
        foreach (Prim p in Lower(commands, matrices, fallback))
        {
            switch (p.Kind)
            {
                case PrimKind.Move:
                    cur = new Poly();
                    polys.Add(cur);
                    cur.Points.Add((p.X1, p.Y1));
                    last = (p.X1, p.Y1);
                    break;
                case PrimKind.Line:
                    cur?.Points.Add((p.X1, p.Y1));
                    last = (p.X1, p.Y1);
                    break;
                case PrimKind.Cubic:
                    if (cur is not null)
                    {
                        const int Steps = 24;
                        for (int i = 1; i <= Steps; i++)
                        {
                            double t = (double)i / Steps, u = 1 - t;
                            cur.Points.Add((
                                u * u * u * last.X + 3 * u * u * t * p.X1 + 3 * u * t * t * p.X2 + t * t * t * p.X3,
                                u * u * u * last.Y + 3 * u * u * t * p.Y1 + 3 * u * t * t * p.Y2 + t * t * t * p.Y3));
                        }
                    }

                    last = (p.X3, p.Y3);
                    break;
                case PrimKind.Close:
                    if (cur is not null)
                    {
                        cur.Closed = true;
                        last = cur.Points[0];
                    }

                    break;
            }
        }

        return polys;
    }

    public static bool Contains(List<Poly> polys, double x, double y, CanvasFillRule rule)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            return false;
        }

        int winding = 0;
        int crossings = 0;
        foreach (Poly poly in polys)
        {
            List<(double X, double Y)> pts = poly.Points;
            if (pts.Count < 2)
            {
                continue;
            }

            for (int i = 0; i < pts.Count; i++)
            {
                (double ax, double ay) = pts[i];
                (double bx, double by) = pts[(i + 1) % pts.Count];
                if ((ay <= y) == (by <= y))
                {
                    continue;
                }

                double xAt = ax + (y - ay) / (by - ay) * (bx - ax);
                if (xAt > x)
                {
                    crossings++;
                    winding += by > ay ? 1 : -1;
                }
            }
        }

        return rule == CanvasFillRule.EvenOdd ? (crossings & 1) == 1 : winding != 0;
    }

    public static bool StrokeContains(List<Poly> polys, double x, double y, double halfWidth)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            return false;
        }

        foreach (Poly poly in polys)
        {
            List<(double X, double Y)> pts = poly.Points;
            if (pts.Count < 2)
            {
                continue;
            }

            int count = poly.Closed ? pts.Count : pts.Count - 1;
            for (int i = 0; i < count; i++)
            {
                (double ax, double ay) = pts[i];
                (double bx, double by) = pts[(i + 1) % pts.Count];
                double dx = bx - ax, dy = by - ay;
                double len2 = dx * dx + dy * dy;
                double t = len2 == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / len2, 0, 1);
                double px = ax + t * dx - x, py = ay + t * dy - y;
                if (px * px + py * py <= halfWidth * halfWidth)
                {
                    return true;
                }
            }
        }

        return false;
    }
}

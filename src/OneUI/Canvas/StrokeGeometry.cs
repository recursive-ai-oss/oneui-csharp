namespace OneUI.Canvas;

/// <summary>
/// The point-in-stroke test of the HTML Standard's <c>isPointInStroke</c>, made on the stroke outline: the body of each segment, the caps
/// of open subpaths, the joins at corners and the dashes. Curves are the 24-step flattening of <see cref="PathGeometry.Flatten"/>, so the
/// answer is exact for lines and within a tiny fraction of a pixel for curves. Works in user space; the caller maps the point back through the
/// current transform, which is how a stroke under a non-uniform scale gets its elliptical pen.
/// </summary>
internal static class StrokeGeometry
{
    private const double Epsilon = 1e-9;

    public static bool Contains(
        List<Poly> polys,
        double x,
        double y,
        double lineWidth,
        CanvasLineCap cap,
        CanvasLineJoin join,
        double miterLimit,
        double[] dash,
        double dashOffset)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y) || !(lineWidth > 0))
        {
            return false;
        }

        double hw = lineWidth / 2;
        double dashTotal = 0;
        foreach (double d in dash)
        {
            dashTotal += d;
        }

        bool dashed = dash.Length > 0 && dashTotal > 0 && double.IsFinite(dashTotal);

        foreach (Poly poly in polys)
        {
            List<(double X, double Y)> pts = Dedupe(poly.Points, poly.Closed);
            if (poly.Points.Count < 2 && !poly.Closed)
            {
                continue; // a lone moveTo draws nothing
            }

            if (pts.Count == 1)
            {
                if (Dot(pts[0], x, y, hw, cap))
                {
                    return true;
                }

                continue;
            }

            if (dashed)
            {
                if (DashedContains(pts, poly.Closed, x, y, hw, cap, join, miterLimit, dash, dashTotal, dashOffset))
                {
                    return true;
                }
            }
            else if (PieceContains(pts, poly.Closed, x, y, hw, cap, join, miterLimit))
            {
                return true;
            }
        }

        return false;
    }

    private static List<(double X, double Y)> Dedupe(List<(double X, double Y)> points, bool closed)
    {
        var list = new List<(double X, double Y)>(points.Count);
        foreach ((double X, double Y) p in points)
        {
            if (list.Count == 0 || Math.Abs(p.X - list[^1].X) > Epsilon || Math.Abs(p.Y - list[^1].Y) > Epsilon)
            {
                list.Add(p);
            }
        }

        if (closed && list.Count > 1 && Math.Abs(list[0].X - list[^1].X) <= Epsilon && Math.Abs(list[0].Y - list[^1].Y) <= Epsilon)
        {
            list.RemoveAt(list.Count - 1);
        }

        return list;
    }

    // A subpath with no length: a round cap draws a disc and a square cap a square, a butt cap nothing.
    private static bool Dot((double X, double Y) p, double x, double y, double hw, CanvasLineCap cap) => cap switch
    {
        CanvasLineCap.Round => (x - p.X) * (x - p.X) + (y - p.Y) * (y - p.Y) <= hw * hw,
        CanvasLineCap.Square => Math.Abs(x - p.X) <= hw && Math.Abs(y - p.Y) <= hw,
        _ => false,
    };

    private static bool PieceContains(List<(double X, double Y)> p, bool closed, double x, double y, double hw, CanvasLineCap cap, CanvasLineJoin join, double miterLimit)
    {
        int n = p.Count;
        int segments = closed ? n : n - 1;
        if (segments < 1)
        {
            return false;
        }

        for (int i = 0; i < segments; i++)
        {
            (double ax, double ay) = p[i];
            (double bx, double by) = p[(i + 1) % n];
            double dx = bx - ax, dy = by - ay;
            double len = Math.Sqrt(dx * dx + dy * dy);
            double ux = dx / len, uy = dy / len;
            double t = (x - ax) * ux + (y - ay) * uy;
            double s = (x - ax) * -uy + (y - ay) * ux;
            if (t >= 0 && t <= len && Math.Abs(s) <= hw)
            {
                return true;
            }

            if (!closed && cap != CanvasLineCap.Butt)
            {
                if (i == 0 && CapContains(ax, ay, -ux, -uy, x, y, hw, cap))
                {
                    return true;
                }

                if (i == segments - 1 && CapContains(bx, by, ux, uy, x, y, hw, cap))
                {
                    return true;
                }
            }
        }

        int firstJoin = closed ? 0 : 1;
        int lastJoin = closed ? n - 1 : n - 2;
        for (int v = firstJoin; v <= lastJoin; v++)
        {
            (double px, double py) = p[(v + n - 1) % n];
            (double cx, double cy) = p[v];
            (double nx, double ny) = p[(v + 1) % n];
            if (JoinContains(px, py, cx, cy, nx, ny, x, y, hw, join, miterLimit))
            {
                return true;
            }
        }

        return false;
    }

    // The cap at an end point (ex, ey) whose outward direction is (ox, oy).
    private static bool CapContains(double ex, double ey, double ox, double oy, double x, double y, double hw, CanvasLineCap cap)
    {
        if (cap == CanvasLineCap.Round)
        {
            return (x - ex) * (x - ex) + (y - ey) * (y - ey) <= hw * hw;
        }

        double t = (x - ex) * ox + (y - ey) * oy;
        double s = (x - ex) * -oy + (y - ey) * ox;
        return t >= 0 && t <= hw && Math.Abs(s) <= hw;
    }

    private static bool JoinContains(double px, double py, double cx, double cy, double nx, double ny, double x, double y, double hw, CanvasLineJoin join, double miterLimit)
    {
        double d1x = cx - px, d1y = cy - py, d2x = nx - cx, d2y = ny - cy;
        double l1 = Math.Sqrt(d1x * d1x + d1y * d1y), l2 = Math.Sqrt(d2x * d2x + d2y * d2y);
        if (l1 == 0 || l2 == 0)
        {
            return false;
        }

        d1x /= l1;
        d1y /= l1;
        d2x /= l2;
        d2y /= l2;
        double cross = d1x * d2y - d1y * d2x;
        double dot = d1x * d2x + d1y * d2y;
        if (Math.Abs(cross) < 1e-12 && dot > 0)
        {
            return false; // straight on: the bodies already meet
        }

        double qx = x - cx, qy = y - cy;
        if (join == CanvasLineJoin.Round)
        {
            return qx * qx + qy * qy <= hw * hw;
        }

        // The outer side of the turn: opposite to the side the path turns towards.
        double side = cross > 0 ? -1 : 1;
        double n1x = -d1y * side * hw, n1y = d1x * side * hw;
        double n2x = -d2y * side * hw, n2y = d2x * side * hw;
        double ax = n1x, ay = n1y, bx = n2x, by = n2y;
        if (InTriangle(qx, qy, 0, 0, ax, ay, bx, by))
        {
            return true;
        }

        if (join == CanvasLineJoin.Miter && dot > -1 + 1e-12)
        {
            // The miter length over the line width is 1 / cos(half the turn angle); 1 + dot = 2 cos²(half angle).
            double ratio = 1 / Math.Sqrt((1 + dot) / 2);
            if (ratio <= miterLimit)
            {
                double k = 1 / (1 + dot);
                double tx = (ax + bx) * k, ty = (ay + by) * k;
                return InTriangle(qx, qy, ax, ay, tx, ty, bx, by) || InTriangle(qx, qy, 0, 0, ax, ay, tx, ty) || InTriangle(qx, qy, 0, 0, tx, ty, bx, by);
            }
        }

        return false;
    }

    private static bool InTriangle(double px, double py, double ax, double ay, double bx, double by, double cx, double cy)
    {
        double d1 = (px - bx) * (ay - by) - (ax - bx) * (py - by);
        double d2 = (px - cx) * (by - cy) - (bx - cx) * (py - cy);
        double d3 = (px - ax) * (cy - ay) - (cx - ax) * (py - ay);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0;
        bool pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    // Walks the outline with the dash pattern. A stretch of the path that is too far from the point to matter is skipped by arithmetic on the
    // pattern phase, so tiny dashes on a long path do not cost a piece each.
    private static bool DashedContains(
        List<(double X, double Y)> p,
        bool closed,
        double x,
        double y,
        double hw,
        CanvasLineCap cap,
        CanvasLineJoin join,
        double miterLimit,
        double[] dash,
        double total,
        double offset)
    {
        int n = p.Count;
        int segments = closed ? n : n - 1;
        double reach = hw * Math.Max(miterLimit, 1.5) + 1e-6;

        // The pattern is a cycle; an odd list was doubled when it was set, so on/off alternates by index.
        double phase = offset % (dash.Length % 2 == 0 ? total : total * 2);
        if (phase < 0)
        {
            phase += dash.Length % 2 == 0 ? total : total * 2;
        }

        int idx = 0;
        double rem = dash[0];
        while (phase > 0 && phase >= rem)
        {
            phase -= rem;
            idx = (idx + 1) % dash.Length;
            rem = dash[idx];
        }

        rem -= phase;

        List<(double X, double Y)>? cur = null;
        for (int i = 0; i < segments; i++)
        {
            (double ax, double ay) = p[i];
            (double bx, double by) = p[(i + 1) % n];
            double dx = bx - ax, dy = by - ay;
            double len = Math.Sqrt(dx * dx + dy * dy);
            double ux = dx / len, uy = dy / len;

            if (DistanceToSegment(x, y, ax, ay, bx, by) > reach)
            {
                if (cur is not null)
                {
                    if (PieceContains(cur, false, x, y, hw, cap, join, miterLimit))
                    {
                        return true;
                    }

                    cur = null;
                }

                Advance(dash, total, len, ref idx, ref rem);
                if (idx % 2 == 0)
                {
                    cur = [(bx, by)];
                }

                continue;
            }

            double pos = 0;
            while (pos < len)
            {
                bool on = idx % 2 == 0;
                double step = Math.Min(rem, len - pos);
                if (on)
                {
                    cur ??= [(ax + ux * pos, ay + uy * pos)];
                    if (rem == 0)
                    {
                        // A zero-length dash: a dot whose direction is the path's, so a square cap lines up with it.
                        var dot = new List<(double X, double Y)> { (ax + ux * pos, ay + uy * pos), (ax + ux * (pos + 1e-7), ay + uy * (pos + 1e-7)) };
                        if (PieceContains(dot, false, x, y, hw, cap, join, miterLimit))
                        {
                            return true;
                        }

                        cur = null;
                    }
                    else
                    {
                        cur.Add((ax + ux * (pos + step), ay + uy * (pos + step)));
                    }
                }

                pos += step;
                rem -= step;
                if (rem <= 1e-12)
                {
                    if (on && cur is not null)
                    {
                        if (PieceContains(cur, false, x, y, hw, cap, join, miterLimit))
                        {
                            return true;
                        }

                        cur = null;
                    }

                    idx = (idx + 1) % dash.Length;
                    rem = dash[idx];
                    if (idx % 2 == 0 && pos < len)
                    {
                        cur = [(ax + ux * pos, ay + uy * pos)];
                    }
                }
            }
        }

        return cur is not null && cur.Count > 1 && PieceContains(cur, false, x, y, hw, cap, join, miterLimit);
    }

    private static void Advance(double[] dash, double total, double length, ref int idx, ref double rem)
    {
        double period = dash.Length % 2 == 0 ? total : total * 2;
        double r = length % period;
        while (r >= rem)
        {
            r -= rem;
            idx = (idx + 1) % dash.Length;
            rem = dash[idx];
        }

        rem -= r;
    }

    private static double DistanceToSegment(double x, double y, double ax, double ay, double bx, double by)
    {
        double dx = bx - ax, dy = by - ay;
        double len2 = dx * dx + dy * dy;
        double t = len2 == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / len2, 0, 1);
        double px = ax + t * dx - x, py = ay + t * dy - y;
        return Math.Sqrt(px * px + py * py);
    }
}

using System.Globalization;

namespace OneUI.Canvas;

/// <summary>Parses SVG path data (SVG 2 §9.3 grammar) into canvas path operations.</summary>
internal static class SvgPathParser
{
    /// <summary>Appends the operations for the data; stops at the first error, keeping what came before it.</summary>
    /// <returns>True when the whole string parsed.</returns>
    public static bool Parse(string data, List<CanvasCommand> output)
    {
        var s = new Scanner(data);
        double cx = 0, cy = 0, sx = 0, sy = 0;
        double lcx = 0, lcy = 0; // last control point, for S and T
        char prev = ' ';
        bool afterClose = false;
        s.SkipWs();
        if (s.End)
        {
            return true;
        }

        if (s.Peek is not ('M' or 'm'))
        {
            return false;
        }

        char cmd = ' ';
        bool first = true;
        while (true)
        {
            s.SkipWs();
            if (s.End)
            {
                return true;
            }

            char c = s.Peek;
            if (char.IsAsciiLetter(c))
            {
                if ("MmZzLlHhVvCcSsQqTtAa".IndexOf(c, StringComparison.Ordinal) < 0)
                {
                    return false;
                }

                cmd = c;
                s.Next();
                if (cmd is 'Z' or 'z')
                {
                    if (!first)
                    {
                        output.Add(new CanvasCommand(CanvasOp.ClosePath));
                        cx = sx;
                        cy = sy;
                        afterClose = true;
                    }

                    prev = 'z';
                    continue;
                }
            }
            else if (cmd == ' ' || cmd is 'Z' or 'z')
            {
                return false;
            }
            else if (cmd == 'M')
            {
                cmd = 'L';
            }
            else if (cmd == 'm')
            {
                cmd = 'l';
            }

            first = false;
            bool rel = char.IsAsciiLetterLower(cmd);
            char up = char.ToUpperInvariant(cmd);
            double ox = rel ? cx : 0, oy = rel ? cy : 0;
            if (afterClose && up != 'M')
            {
                output.Add(new CanvasCommand(CanvasOp.MoveTo, sx, sy));
                afterClose = false;
            }

            switch (up)
            {
                case 'M':
                    {
                        if (!s.Number(out double x) || !s.Number(out double y))
                        {
                            return false;
                        }

                        cx = sx = ox + x;
                        cy = sy = oy + y;
                        afterClose = false;
                        output.Add(new CanvasCommand(CanvasOp.MoveTo, cx, cy));
                        break;
                    }

                case 'L':
                    {
                        if (!s.Number(out double x) || !s.Number(out double y))
                        {
                            return false;
                        }

                        cx = ox + x;
                        cy = oy + y;
                        output.Add(new CanvasCommand(CanvasOp.LineTo, cx, cy));
                        break;
                    }

                case 'H':
                    {
                        if (!s.Number(out double x))
                        {
                            return false;
                        }

                        cx = ox + x;
                        output.Add(new CanvasCommand(CanvasOp.LineTo, cx, cy));
                        break;
                    }

                case 'V':
                    {
                        if (!s.Number(out double y))
                        {
                            return false;
                        }

                        cy = oy + y;
                        output.Add(new CanvasCommand(CanvasOp.LineTo, cx, cy));
                        break;
                    }

                case 'C':
                    {
                        if (!s.Number(out double x1) || !s.Number(out double y1) || !s.Number(out double x2) || !s.Number(out double y2) || !s.Number(out double x) || !s.Number(out double y))
                        {
                            return false;
                        }

                        output.Add(new CanvasCommand(CanvasOp.BezierCurveTo, ox + x1, oy + y1, ox + x2, oy + y2, ox + x, oy + y));
                        lcx = ox + x2;
                        lcy = oy + y2;
                        cx = ox + x;
                        cy = oy + y;
                        break;
                    }

                case 'S':
                    {
                        if (!s.Number(out double x2) || !s.Number(out double y2) || !s.Number(out double x) || !s.Number(out double y))
                        {
                            return false;
                        }

                        double x1 = prev is 'C' or 'S' ? 2 * cx - lcx : cx;
                        double y1 = prev is 'C' or 'S' ? 2 * cy - lcy : cy;
                        output.Add(new CanvasCommand(CanvasOp.BezierCurveTo, x1, y1, ox + x2, oy + y2, ox + x, oy + y));
                        lcx = ox + x2;
                        lcy = oy + y2;
                        cx = ox + x;
                        cy = oy + y;
                        break;
                    }

                case 'Q':
                    {
                        if (!s.Number(out double x1) || !s.Number(out double y1) || !s.Number(out double x) || !s.Number(out double y))
                        {
                            return false;
                        }

                        output.Add(new CanvasCommand(CanvasOp.QuadraticCurveTo, ox + x1, oy + y1, ox + x, oy + y));
                        lcx = ox + x1;
                        lcy = oy + y1;
                        cx = ox + x;
                        cy = oy + y;
                        break;
                    }

                case 'T':
                    {
                        if (!s.Number(out double x) || !s.Number(out double y))
                        {
                            return false;
                        }

                        double x1 = prev is 'Q' or 'T' ? 2 * cx - lcx : cx;
                        double y1 = prev is 'Q' or 'T' ? 2 * cy - lcy : cy;
                        output.Add(new CanvasCommand(CanvasOp.QuadraticCurveTo, x1, y1, ox + x, oy + y));
                        lcx = x1;
                        lcy = y1;
                        cx = ox + x;
                        cy = oy + y;
                        break;
                    }

                case 'A':
                    {
                        if (!s.Number(out double rx) || !s.Number(out double ry) || !s.Number(out double rot) || !s.Flag(out bool large) || !s.Flag(out bool sweep) || !s.Number(out double x) || !s.Number(out double y))
                        {
                            return false;
                        }

                        Arc(output, cx, cy, rx, ry, rot, large, sweep, ox + x, oy + y);
                        cx = ox + x;
                        cy = oy + y;
                        break;
                    }
            }

            prev = up;
        }
    }

    // SVG 2 Appendix B.2.4, conversion from endpoint to centre parameterization.
    private static void Arc(List<CanvasCommand> output, double x1, double y1, double rx, double ry, double rotDeg, bool large, bool sweep, double x2, double y2)
    {
        if (x1 == x2 && y1 == y2)
        {
            return;
        }

        rx = Math.Abs(rx);
        ry = Math.Abs(ry);
        if (rx == 0 || ry == 0)
        {
            output.Add(new CanvasCommand(CanvasOp.LineTo, x2, y2));
            return;
        }

        double phi = rotDeg * Math.PI / 180;
        double cp = Math.Cos(phi), sp = Math.Sin(phi);
        double dx = (x1 - x2) / 2, dy = (y1 - y2) / 2;
        double x1p = cp * dx + sp * dy, y1p = -sp * dx + cp * dy;
        double lambda = x1p * x1p / (rx * rx) + y1p * y1p / (ry * ry);
        if (lambda > 1)
        {
            double sq = Math.Sqrt(lambda);
            rx *= sq;
            ry *= sq;
        }

        double num = rx * rx * ry * ry - rx * rx * y1p * y1p - ry * ry * x1p * x1p;
        double den = rx * rx * y1p * y1p + ry * ry * x1p * x1p;
        double coef = (large == sweep ? -1 : 1) * Math.Sqrt(Math.Max(0, num / den));
        double cxp = coef * (rx * y1p / ry), cyp = coef * (-ry * x1p / rx);
        double cx = cp * cxp - sp * cyp + (x1 + x2) / 2, cy = sp * cxp + cp * cyp + (y1 + y2) / 2;
        double ux = (x1p - cxp) / rx, uy = (y1p - cyp) / ry, vx = (-x1p - cxp) / rx, vy = (-y1p - cyp) / ry;
        double theta = Math.Atan2(uy, ux);
        double delta = Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
        if (!sweep && delta > 0)
        {
            delta -= 2 * Math.PI;
        }
        else if (sweep && delta < 0)
        {
            delta += 2 * Math.PI;
        }

        output.Add(new CanvasCommand(CanvasOp.Ellipse, Numbers: [cx, cy, rx, ry, phi, theta, theta + delta, delta < 0 ? 1 : 0]));
    }

    private ref struct Scanner
    {
        private readonly ReadOnlySpan<char> _s;
        private int _i;

        public Scanner(string s)
        {
            _s = s;
            _i = 0;
        }

        public readonly bool End => _i >= _s.Length;

        public readonly char Peek => _s[_i];

        public void Next() => _i++;

        public void SkipWs()
        {
            while (_i < _s.Length && (_s[_i] is ' ' or '\t' or '\n' or '\r' or '\f'))
            {
                _i++;
            }
        }

        private void SkipSep()
        {
            SkipWs();
            if (_i < _s.Length && _s[_i] == ',')
            {
                _i++;
                SkipWs();
            }
        }

        public bool Flag(out bool value)
        {
            SkipWs();
            value = false;
            if (_i >= _s.Length || _s[_i] is not ('0' or '1'))
            {
                return false;
            }

            value = _s[_i] == '1';
            _i++;
            SkipSep();
            return true;
        }

        public bool Number(out double value)
        {
            SkipWs();
            value = 0;
            int start = _i;
            int i = _i;
            if (i < _s.Length && _s[i] is '+' or '-')
            {
                i++;
            }

            int digits = 0;
            while (i < _s.Length && char.IsAsciiDigit(_s[i]))
            {
                i++;
                digits++;
            }

            if (i < _s.Length && _s[i] == '.')
            {
                i++;
                while (i < _s.Length && char.IsAsciiDigit(_s[i]))
                {
                    i++;
                    digits++;
                }
            }

            if (digits == 0)
            {
                return false;
            }

            if (i < _s.Length && _s[i] is 'e' or 'E')
            {
                int j = i + 1;
                if (j < _s.Length && _s[j] is '+' or '-')
                {
                    j++;
                }

                int ed = 0;
                while (j < _s.Length && char.IsAsciiDigit(_s[j]))
                {
                    j++;
                    ed++;
                }

                if (ed > 0)
                {
                    i = j;
                }
            }

            if (!double.TryParse(_s[start..i], NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !double.IsFinite(value))
            {
                return false;
            }

            _i = i;
            SkipSep();
            return true;
        }
    }
}

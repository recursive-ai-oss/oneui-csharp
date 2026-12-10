namespace OneUI.Canvas;

/// <summary>A 2D affine transform in the form of the DOM's <c>DOMMatrix</c> and the canvas <c>transform</c> arguments: <c>x' = A x + C y + E</c>, <c>y' = B x + D y + F</c>.</summary>
/// <param name="A">Horizontal scale (<c>a</c>, <c>m11</c>).</param>
/// <param name="B">Vertical skew (<c>b</c>, <c>m12</c>).</param>
/// <param name="C">Horizontal skew (<c>c</c>, <c>m21</c>).</param>
/// <param name="D">Vertical scale (<c>d</c>, <c>m22</c>).</param>
/// <param name="E">Horizontal translation (<c>e</c>, <c>m41</c>).</param>
/// <param name="F">Vertical translation (<c>f</c>, <c>m42</c>).</param>
public readonly record struct CanvasMatrix(double A, double B, double C, double D, double E, double F)
{
    /// <summary>The identity transform.</summary>
    public static CanvasMatrix Identity => new(1, 0, 0, 1, 0, 0);

    /// <summary>Whether every component is a finite number.</summary>
    public bool IsFinite => double.IsFinite(A) && double.IsFinite(B) && double.IsFinite(C) && double.IsFinite(D) && double.IsFinite(E) && double.IsFinite(F);

    /// <summary>The determinant of the linear part.</summary>
    public double Determinant => A * D - B * C;

    /// <summary>Returns <c>this × other</c>: <paramref name="other"/> is applied first, as <c>transform()</c> multiplies on the right.</summary>
    /// <param name="other">The matrix to apply before this one.</param>
    /// <returns>The product.</returns>
    public CanvasMatrix Multiply(CanvasMatrix other) => new(
        A * other.A + C * other.B,
        B * other.A + D * other.B,
        A * other.C + C * other.D,
        B * other.C + D * other.D,
        A * other.E + C * other.F + E,
        B * other.E + D * other.F + F);

    /// <summary>Maps a point.</summary>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <returns>The transformed point.</returns>
    public (double X, double Y) Transform(double x, double y) => (A * x + C * y + E, B * x + D * y + F);

    /// <summary>The inverse transform, or <see langword="null"/> when the matrix is singular or not finite.</summary>
    /// <returns>The inverse.</returns>
    public CanvasMatrix? Invert()
    {
        double det = Determinant;
        if (det == 0 || !double.IsFinite(det) || !IsFinite)
        {
            return null;
        }

        return new CanvasMatrix(D / det, -B / det, -C / det, A / det, (C * F - D * E) / det, (B * E - A * F) / det);
    }
}

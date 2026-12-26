using Avalonia;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Overlays;

/// <summary>
/// Converts image positions to positions on the surface being drawn on, which is either the panel or a
/// full-resolution bitmap. A surface position is <c>Origin + image position × Scale</c>.
/// </summary>
/// <param name="Origin">The surface position of the image's top-left corner.</param>
/// <param name="Scale">Surface units per image pixel.</param>
/// <param name="RenderScaling">Physical pixels per surface unit.</param>
internal readonly record struct OverlayMapping(Point Origin, double Scale, double RenderScaling)
{
    /// <summary>Maps an image position to the surface.</summary>
    public Point Map(PointF point) => new(Origin.X + (point.X * Scale), Origin.Y + (point.Y * Scale));

    /// <summary>Maps an image rectangle to the surface.</summary>
    public Rect Map(RectangleF rect) => new(Map(rect.Location), new Size(Map(rect.Width), Map(rect.Height)));

    /// <summary>Maps an image distance to the surface.</summary>
    public double Map(float distance) => distance * Scale;

    /// <summary>Maps a surface position to the image.</summary>
    public PointF MapBack(Point point) =>
        new((float)((point.X - Origin.X) / Scale), (float)((point.Y - Origin.Y) / Scale));

    /// <summary>
    /// Moves the centre of a horizontal or vertical line to the nearest position that puts its edge on a
    /// physical pixel boundary, so that thin lines are sharp.
    /// </summary>
    /// <param name="position">The surface position of the line's centre, across the line.</param>
    /// <param name="thickness">The line's thickness in surface units.</param>
    public double Snap(double position, double thickness)
    {
        double halfThickness = thickness * RenderScaling / 2;

        // Slightly more than a half, so that rounding noise cannot move a rectangle's two edges differently.
        return (Math.Floor((position * RenderScaling) - halfThickness + 0.501) + halfThickness) / RenderScaling;
    }

    /// <summary>
    /// Whether every surface position, size or angle is finite. The renderer works in single precision
    /// physical pixels, so values too large for that count as infinite.
    /// </summary>
    public bool AreFinite(params ReadOnlySpan<double> values)
    {
        foreach (double value in values)
        {
            if (!float.IsFinite((float)(value * RenderScaling))) { return false; }
        }

        return true;
    }

    /// <summary>Whether both coordinates are finite, as for <see cref="AreFinite"/>.</summary>
    public bool IsFinite(Point point) => AreFinite(point.X, point.Y);
}

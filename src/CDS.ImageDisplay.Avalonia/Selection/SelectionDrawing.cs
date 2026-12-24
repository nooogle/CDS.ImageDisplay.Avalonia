using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// Draws the parts that the selection tools have in common: coloured lines and handles with a black edge,
/// which shows them on an image of any colour. Their sizes do not change with zoom.
/// </summary>
/// <remarks>
/// There are no dashes, nor curves that grow with zoom, because Avalonia can take seconds to draw those.
/// </remarks>
internal static class SelectionDrawing
{
    // In device-independent units. The edge is what shows of a wider black line underneath.
    private const double LineThickness = 2;
    private const double EdgeThickness = 4;

    // The handle's width includes its edge.
    private const double HandleSize = 8;
    private const double HandleEdgeThickness = 1;

    private static readonly ImmutablePen s_edgePen = new(Brushes.Black.ToImmutable(), EdgeThickness);
    private static readonly ImmutablePen s_handlePen = new(Brushes.Black.ToImmutable(), HandleEdgeThickness);


    /// <summary>Draws the outline of an image rectangle.</summary>
    public static void DrawRectangle(DrawingContext context, OverlayMapping mapping, RectangleF rect, Color color)
    {
        Rect mapped = mapping.Map(rect);

        // Snapped once, for the coloured line. Snapping the black one too could put it off centre, so at some
        // screen scales its outer edge is soft instead.
        var snapped = new Rect(
            new Point(mapping.Snap(mapped.Left, LineThickness), mapping.Snap(mapped.Top, LineThickness)),
            new Point(mapping.Snap(mapped.Right, LineThickness), mapping.Snap(mapped.Bottom, LineThickness)));

        context.DrawRectangle(null, s_edgePen, snapped);
        context.DrawRectangle(null, CreateLinePen(color), snapped);
    }


    /// <summary>Draws a line between two image positions.</summary>
    public static void DrawLine(DrawingContext context, OverlayMapping mapping, PointF start, PointF end, Color color)
    {
        Point from = mapping.Map(start);
        Point to = mapping.Map(end);

        // Only these can be sharp. Snapped once, as for a rectangle.
        if (start.Y == end.Y)
        {
            double y = mapping.Snap(from.Y, LineThickness);
            (from, to) = (from.WithY(y), to.WithY(y));
        }
        else if (start.X == end.X)
        {
            double x = mapping.Snap(from.X, LineThickness);
            (from, to) = (from.WithX(x), to.WithX(x));
        }

        context.DrawLine(s_edgePen, from, to);
        context.DrawLine(CreateLinePen(color), from, to);
    }


    /// <summary>Draws a handle at a position on the panel.</summary>
    public static void DrawHandle(DrawingContext context, Point centre, Color color)
    {
        // The pen is centred on the outline, so half of it is outside.
        const double radius = (HandleSize - HandleEdgeThickness) / 2;

        context.DrawEllipse(OverlayPens.CreateBrush(color), s_handlePen, centre, radius, radius);
    }


    private static ImmutablePen CreateLinePen(Color color) => new(OverlayPens.CreateBrush(color), LineThickness);
}

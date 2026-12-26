using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Selection;

/// <summary>
/// Draws the parts that the selection tools have in common: coloured lines, handles and markers with a black edge,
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

    private const double MarkerRadius = 6;
    private const double MarkerDotSize = 3;

    // From the centre of a marker to the top-left corner of its number, both across and down.
    private const double NumberOffset = MarkerRadius;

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


    /// <summary>Draws a numbered circle with a dot in the middle, at a position on the panel.</summary>
    public static void DrawMarker(
        DrawingContext context, OverlayMapping mapping, Point centre, MarkerNumber number, Color color)
    {
        // Moved by up to half a physical pixel, which makes the dot sharp and keeps it in the middle of the circle.
        centre = new Point(mapping.Snap(centre.X, MarkerDotSize), mapping.Snap(centre.Y, MarkerDotSize));

        context.DrawEllipse(null, s_edgePen, centre, MarkerRadius, MarkerRadius);
        context.DrawEllipse(null, CreateLinePen(color), centre, MarkerRadius, MarkerRadius);

        const double dotRadius = MarkerDotSize / 2;
        context.FillRectangle(
            OverlayPens.CreateBrush(color),
            new Rect(centre.X - dotRadius, centre.Y - dotRadius, MarkerDotSize, MarkerDotSize));

        Point corner = centre + new Vector(NumberOffset, NumberOffset);
        context.DrawText(number.Shadow, corner + new Vector(MarkerNumber.ShadowOffset, MarkerNumber.ShadowOffset));
        context.DrawText(number.Text, corner);
    }


    /// <summary>
    /// Whether any part of a marker may be in view. It needs no text to be laid out, so it can be a little generous.
    /// </summary>
    public static bool IsMarkerInView(Point centre, int number, Size panelSize)
    {
        // The last unit is for snapping.
        const double reach = MarkerRadius + (EdgeThickness / 2) + 1;

        // No digit is wider than the font size, and no line of text is twice as high.
        int digits = number.ToString(CultureInfo.InvariantCulture).Length;
        double reachRight = NumberOffset + MarkerNumber.ShadowOffset + (digits * MarkerNumber.FontSize) + 1;
        const double reachDown = NumberOffset + MarkerNumber.ShadowOffset + (2 * MarkerNumber.FontSize) + 1;

        return centre.X - reach < panelSize.Width
            && centre.Y - reach < panelSize.Height
            && centre.X + reachRight > 0
            && centre.Y + reachDown > 0;
    }


    private static ImmutablePen CreateLinePen(Color color) => new(OverlayPens.CreateBrush(color), LineThickness);
}


/// <summary>
/// The laid-out number of a marker. Create it on the UI thread only.
/// </summary>
internal sealed class MarkerNumber(int number, Color color)
{
    /// <summary>The font size, in device-independent units.</summary>
    public const double FontSize = 11;

    /// <summary>How far the shadow is to the right of the number, and below it.</summary>
    public const double ShadowOffset = 1;

    /// <summary>The number in the marker's colour.</summary>
    public FormattedText Text { get; } = Create(number, color);

    /// <summary>The number in black, to draw under <see cref="Text"/>.</summary>
    public FormattedText Shadow { get; } = Create(number, Color.Black);

    private static FormattedText Create(int number, Color color) => TextShape.CreateFormattedText(
        number.ToString(CultureInfo.InvariantCulture), color, FontSize, FontFamily.DefaultFontFamilyName, Overlays.FontStyle.Bold);
}

using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Color = System.Drawing.Color;
using MediaFontStyle = Avalonia.Media.FontStyle;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Overlays;

/// <summary>
/// Something drawn over the image. Positions and sizes are in image pixels, measured from the top-left
/// corner of the top-left pixel. Line widths, crosshair arms and text are in device-independent units.
/// Shapes are immutable, so any thread can create them.
/// </summary>
internal abstract record OverlayShape
{
    /// <summary>
    /// Draws the shape. Call on the UI thread only. A shape with a position, size or angle that is not a
    /// finite number is not drawn.
    /// </summary>
    internal abstract void Draw(DrawingContext context, OverlayMapping mapping);

    /// <summary>
    /// Moves the origin to <paramref name="centre"/> and turns clockwise about it, until disposed.
    /// </summary>
    private protected static DrawingContext.PushedState PushRotation(DrawingContext context, Point centre, float angleDegrees) =>
        context.PushTransform(
            Matrix.CreateRotation(double.DegreesToRadians(angleDegrees)) * Matrix.CreateTranslation(centre.X, centre.Y));

    /// <summary>A rectangle of the given size, centred on the origin.</summary>
    private protected static Rect CentredRect(double width, double height) => new(-width / 2, -height / 2, width, height);
}


/// <summary>An upright rectangle.</summary>
internal sealed record RectangleShape(RectangleF Rect, LineStyle Lines, Color? Fill) : OverlayShape
{
    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        if (Rect.Width < 0 || Rect.Height < 0) { return; }

        Rect rect = mapping.Map(Rect);
        double thickness = Lines.Thickness;
        if (!mapping.AreFinite(rect.X, rect.Y, rect.Width, rect.Height, rect.Right, rect.Bottom, thickness)) { return; }

        var snapped = new Rect(
            new Point(mapping.Snap(rect.Left, thickness), mapping.Snap(rect.Top, thickness)),
            new Point(mapping.Snap(rect.Right, thickness), mapping.Snap(rect.Bottom, thickness)));

        context.DrawRectangle(OverlayPens.CreateFill(Fill), OverlayPens.CreatePen(Lines), snapped);
    }
}


/// <summary>A circle.</summary>
internal sealed record CircleShape(PointF Centre, float Radius, LineStyle Lines, Color? Fill) : OverlayShape
{
    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        if (Radius <= 0) { return; }

        Point centre = mapping.Map(Centre);
        double radius = mapping.Map(Radius);
        if (!mapping.IsFinite(centre) || !mapping.AreFinite(radius, Lines.Thickness)) { return; }

        context.DrawEllipse(OverlayPens.CreateFill(Fill), OverlayPens.CreatePen(Lines), centre, radius, radius);
    }
}


/// <summary>An ellipse. The axes are full lengths, and the major axis is turned clockwise from horizontal.</summary>
internal sealed record EllipseShape(
    PointF Centre, float MajorAxis, float MinorAxis, float AngleDegrees, LineStyle Lines, Color? Fill) : OverlayShape
{
    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        if (MajorAxis < 0 || MinorAxis < 0) { return; }

        Point centre = mapping.Map(Centre);
        double major = mapping.Map(MajorAxis);
        double minor = mapping.Map(MinorAxis);
        if (!mapping.IsFinite(centre) || !mapping.AreFinite(major, minor, AngleDegrees, Lines.Thickness)) { return; }

        using (PushRotation(context, centre, AngleDegrees))
        {
            context.DrawEllipse(OverlayPens.CreateFill(Fill), OverlayPens.CreatePen(Lines), CentredRect(major, minor));
        }
    }
}


/// <summary>A rectangle turned clockwise about its centre.</summary>
internal sealed record RotatedRectangleShape(
    PointF Centre, float Width, float Height, float AngleDegrees, LineStyle Lines, Color? Fill) : OverlayShape
{
    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        if (Width < 0 || Height < 0) { return; }

        Point centre = mapping.Map(Centre);
        double width = mapping.Map(Width);
        double height = mapping.Map(Height);
        if (!mapping.IsFinite(centre) || !mapping.AreFinite(width, height, AngleDegrees, Lines.Thickness)) { return; }

        using (PushRotation(context, centre, AngleDegrees))
        {
            context.DrawRectangle(OverlayPens.CreateFill(Fill), OverlayPens.CreatePen(Lines), CentredRect(width, height));
        }
    }
}


/// <summary>
/// A ring, or a slice of one, that is <paramref name="Thickness"/> wide and centred on an ellipse. Angles are
/// in degrees, clockwise from the major axis.
/// </summary>
internal sealed record DonutShape(
    PointF Centre,
    float SemiMajorAxis,
    float SemiMinorAxis,
    float Thickness,
    float StartAngle,
    float SweepAngle,
    float MajorAxisAngleDegrees,
    LineStyle Lines,
    Color? Fill) : OverlayShape
{
    // How far the straight pieces of an arc may stray from the curve, in surface units.
    private const double ArcTolerance = 0.05;

    // The limits keep tiny arcs round, and huge ones from needing millions of pieces.
    private const int MinArcPieces = 8;
    private const int MaxArcPieces = 5000;


    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        if (SemiMajorAxis <= 0 || SemiMinorAxis <= 0 || SweepAngle == 0) { return; }

        Point centre = mapping.Map(Centre);
        double major = mapping.Map(SemiMajorAxis);
        double minor = mapping.Map(SemiMinorAxis);
        double halfThickness = Math.Abs(mapping.Map(Thickness)) / 2;
        var outer = new Size(major + halfThickness, minor + halfThickness);

        if (!mapping.IsFinite(centre) ||
            !mapping.AreFinite(outer.Width, outer.Height, StartAngle, SweepAngle, MajorAxisAngleDegrees, Lines.Thickness))
        {
            return;
        }

        // Without room for a hole, the shape is filled to its centre.
        Size? inner = major > halfThickness && minor > halfThickness
            ? new Size(major - halfThickness, minor - halfThickness)
            : null;

        Geometry geometry = Math.Abs(SweepAngle) >= 360 ? CreateRing(outer, inner) : CreateSlice(outer, inner);

        using (PushRotation(context, centre, MajorAxisAngleDegrees))
        {
            context.DrawGeometry(OverlayPens.CreateFill(Fill), OverlayPens.CreatePen(Lines), geometry);
        }
    }


    // Two closed ellipses, because the ends of a slice would leave a line across the ring.
    private static StreamGeometry CreateRing(Size outer, Size? inner)
    {
        var ring = new StreamGeometry();
        using (StreamGeometryContext path = ring.Open())
        {
            path.SetFillRule(FillRule.EvenOdd);
            AddEllipse(path, outer);
            if (inner is { } hole) { AddEllipse(path, hole); }
        }

        return ring;
    }


    private static void AddEllipse(StreamGeometryContext path, Size radii)
    {
        path.BeginFigure(PointOnEllipse(radii, 0), isFilled: true);
        AddArc(path, radii, 0, 2 * Math.PI);
        path.EndFigure(isClosed: true);
    }


    private StreamGeometry CreateSlice(Size outer, Size? inner)
    {
        double start = double.DegreesToRadians(StartAngle);
        double end = double.DegreesToRadians((double)StartAngle + SweepAngle);

        var slice = new StreamGeometry();
        using (StreamGeometryContext path = slice.Open())
        {
            path.BeginFigure(PointOnEllipse(outer, ToParameter(outer, start)), isFilled: true);
            AddArc(path, outer, start, end);

            if (inner is { } hole)
            {
                path.LineTo(PointOnEllipse(hole, ToParameter(hole, end)));
                AddArc(path, hole, end, start);
            }
            else
            {
                path.LineTo(default);
            }

            path.EndFigure(isClosed: true);
        }

        return slice;
    }


    // Continues the path from the start angle, where it must already be, to the end angle. It uses short straight
    // lines because Avalonia can take many seconds to measure a dashed outline that has curves.
    private static void AddArc(StreamGeometryContext path, Size radii, double startAngle, double endAngle)
    {
        double start = ToParameter(radii, startAngle);
        double sweep = ToParameter(radii, endAngle) - start;

        // A line across an angle strays from the curve by at most radius × angle² / 8.
        double largestStep = Math.Sqrt(8 * ArcTolerance / Math.Max(radii.Width, radii.Height));
        int pieces = (int)Math.Clamp(Math.Ceiling(Math.Abs(sweep) / largestStep), MinArcPieces, MaxArcPieces);

        for (int i = 1; i <= pieces; i++)
        {
            path.LineTo(PointOnEllipse(radii, start + (sweep * i / pieces)));
        }
    }


    // Converts an angle measured at the centre, as GDI+ uses, to the ellipse's parameter in the same turn.
    private static double ToParameter(Size radii, double angle)
    {
        double parameter = Math.Atan2(radii.Width * Math.Sin(angle), radii.Height * Math.Cos(angle));
        return angle + Math.IEEERemainder(parameter - angle, 2 * Math.PI);
    }


    private static Point PointOnEllipse(Size radii, double parameter) =>
        new(radii.Width * Math.Cos(parameter), radii.Height * Math.Sin(parameter));
}


/// <summary>A straight line.</summary>
internal sealed record LineShape(PointF Start, PointF End, LineStyle Lines) : OverlayShape
{
    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        Point start = mapping.Map(Start);
        Point end = mapping.Map(End);
        double thickness = Lines.Thickness;
        if (!mapping.IsFinite(start) || !mapping.IsFinite(end) || !mapping.AreFinite(thickness)) { return; }

        if (Start.Y == End.Y)
        {
            double y = mapping.Snap(start.Y, thickness);
            (start, end) = (start.WithY(y), end.WithY(y));
        }
        else if (Start.X == End.X)
        {
            double x = mapping.Snap(start.X, thickness);
            (start, end) = (start.WithX(x), end.WithX(x));
        }

        context.DrawLine(OverlayPens.CreatePen(Lines), start, end);
    }
}


/// <summary>A closed polygon. Fewer than three points draw nothing.</summary>
internal sealed record PolygonShape(PointF[] Points, LineStyle Lines, Color? Fill) : OverlayShape
{
    /// <summary>The corners: a copy, so that the caller can reuse its array.</summary>
    public PointF[] Points { get; } = [.. Points];

    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        if (Points.Length < 3 || !mapping.AreFinite(Lines.Thickness)) { return; }

        var corners = new Point[Points.Length];
        for (int i = 0; i < corners.Length; i++)
        {
            corners[i] = mapping.Map(Points[i]);
            if (!mapping.IsFinite(corners[i])) { return; }
        }

        var polygon = new PolylineGeometry(corners, isFilled: true);
        context.DrawGeometry(OverlayPens.CreateFill(Fill), OverlayPens.CreatePen(Lines), polygon);
    }
}


/// <summary>Four arms around a gap. Only the centre follows the image.</summary>
internal sealed record CrosshairShape(PointF Centre, float Length, float CentreGap, LineStyle Lines) : OverlayShape
{
    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        Point centre = mapping.Map(Centre);
        double near = CentreGap;
        double far = near + Length;
        double thickness = Lines.Thickness;
        if (!mapping.IsFinite(centre) || !mapping.AreFinite(near, far, thickness)) { return; }

        double x = mapping.Snap(centre.X, thickness);
        double y = mapping.Snap(centre.Y, thickness);
        ImmutablePen pen = OverlayPens.CreatePen(Lines);

        context.DrawLine(pen, new Point(x, y - far), new Point(x, y - near));
        context.DrawLine(pen, new Point(x, y + near), new Point(x, y + far));
        context.DrawLine(pen, new Point(x - far, y), new Point(x - near, y));
        context.DrawLine(pen, new Point(x + near, y), new Point(x + far, y));
    }
}


/// <summary>Text whose top-left corner follows the image.</summary>
internal sealed record TextShape(
    string Text, PointF Location, Color Color, double FontSize, string FontName, FontStyle FontStyle) : OverlayShape
{
    // Laying out text is slow, so it is done once. It must happen on the UI thread, so not in the constructor.
    // A copy made with "with" after drawing would keep the old text.
    private FormattedText? _formattedText;

    internal override void Draw(DrawingContext context, OverlayMapping mapping)
    {
        Point location = mapping.Map(Location);
        if (string.IsNullOrWhiteSpace(Text) || !mapping.IsFinite(location) || !mapping.AreFinite(FontSize)) { return; }

        _formattedText ??= CreateFormattedText(Text, Color, FontSize, FontName, FontStyle);
        context.DrawText(_formattedText, location);
    }


    /// <summary>Lays out text. Call on the UI thread only. A default font replaces one that is not installed.</summary>
    internal static FormattedText CreateFormattedText(
        string text, Color color, double fontSize, string fontName, FontStyle fontStyle)
    {
        MediaFontStyle style = fontStyle.HasFlag(FontStyle.Italic) ? MediaFontStyle.Italic : MediaFontStyle.Normal;
        FontWeight weight = fontStyle.HasFlag(FontStyle.Bold) ? FontWeight.Bold : FontWeight.Normal;
        var typeface = new Typeface(fontName, style, weight);

        // Avalonia replaces an ordinary unknown name itself, but throws for a font resource it cannot find.
        if (!FontManager.Current.TryGetGlyphTypeface(typeface, out _))
        {
            typeface = new Typeface(FontFamily.Default, style, weight);
        }

        var formatted = new FormattedText(
            text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, fontSize, OverlayPens.CreateBrush(color));

        var decorations = new TextDecorationCollection();
        if (fontStyle.HasFlag(FontStyle.Underline)) { decorations.AddRange(TextDecorations.Underline); }
        if (fontStyle.HasFlag(FontStyle.Strikeout)) { decorations.AddRange(TextDecorations.Strikethrough); }
        if (decorations.Count > 0) { formatted.SetTextDecorations(decorations); }

        return formatted;
    }
}

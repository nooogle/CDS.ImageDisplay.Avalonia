using CDS.ImageDisplay.Overlays;
using OpenCvSharp;
using Color = System.Drawing.Color;

namespace CDS.ImageDisplay.OpenCv;

/// <summary>
/// Overloads of the <see cref="OverlayManager"/> <c>Add*</c> methods that take OpenCvSharp geometry
/// types, so OpenCV results can be drawn without converting them first.
/// </summary>
/// <remarks>
/// <para>
/// OpenCV counts whole numbers as pixel centres; the <see cref="OverlayManager"/> measures from pixel
/// corners. So half a pixel is added to the points and centres of circles, ellipses, rotated rectangles,
/// lines, polygons and crosshairs, which then sit on the pixels OpenCV meant. It is not added for upright
/// rectangles, whose edges are already pixel edges, or for text.
/// </para>
/// <para>
/// Sizes are in image pixels. Line widths, crosshair arms and gaps, and font sizes are in
/// device-independent units, so they do not change with zoom.
/// </para>
/// </remarks>
public static class OverlayManagerExtensions
{
    /// <summary>
    /// Adds a rectangle.
    /// </summary>
    /// <remarks>Half a pixel is not added: a rectangle's edges already lie on pixel edges.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="rect">The rectangle, in image coordinates.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddRectangle(
        this OverlayManager overlays,
        Rect rect,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddRectangle(rect.ToDrawingRectangle(), lineColor, lineWidth, fillColor, lineStyle);


    /// <summary>
    /// Adds a rectangle.
    /// </summary>
    /// <remarks>Half a pixel is not added: a rectangle's edges already lie on pixel edges.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="rect">The rectangle, in image coordinates.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddRectangle(
        this OverlayManager overlays,
        Rect2f rect,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddRectangle(rect.ToDrawingRectangleF(), lineColor, lineWidth, fillColor, lineStyle);


    /// <summary>
    /// Adds a circle.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="centre">The centre, as OpenCV measures it.</param>
    /// <param name="radius">The radius, in image pixels.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddCircle(
        this OverlayManager overlays,
        Point centre,
        float radius,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddCircle(centre.ToCorner(), radius, lineColor, lineWidth, fillColor, lineStyle);


    /// <summary>
    /// Adds a circle.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="centre">The centre, as OpenCV measures it.</param>
    /// <param name="radius">The radius, in image pixels.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddCircle(
        this OverlayManager overlays,
        Point2f centre,
        float radius,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddCircle(centre.ToPixelCornerPointF(), radius, lineColor, lineWidth, fillColor, lineStyle);


    /// <summary>
    /// Adds the ellipse inscribed in a <see cref="RotatedRect"/>, as drawn by
    /// <c>Cv2.Ellipse(Mat, RotatedRect, …)</c> and returned by <c>Cv2.FitEllipse</c>.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate of the centre, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="box">The bounding box: its centre, full width and height, and clockwise rotation in degrees.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddEllipse(
        this OverlayManager overlays,
        RotatedRect box,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddEllipse(
            box.Center.ToPixelCornerPointF(),
            box.Size.Width,
            box.Size.Height,
            box.Angle,
            lineColor,
            lineWidth,
            fillColor,
            lineStyle);


    /// <summary>
    /// Adds a rotated rectangle, as returned by <c>Cv2.MinAreaRect</c>.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate of the centre, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="rect">The rectangle: its centre, full width and height, and clockwise rotation in degrees.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddRotatedRectangle(
        this OverlayManager overlays,
        RotatedRect rect,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddRotatedRectangle(
            rect.Center.ToPixelCornerPointF(),
            rect.Size.Width,
            rect.Size.Height,
            rect.Angle,
            lineColor,
            lineWidth,
            fillColor,
            lineStyle);


    /// <summary>
    /// Adds a straight line.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate of both ends, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="start">The start point, as OpenCV measures it.</param>
    /// <param name="end">The end point, as OpenCV measures it.</param>
    /// <param name="lineColor">The line colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The line width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="lineStyle">The line dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddLine(
        this OverlayManager overlays,
        Point start,
        Point end,
        Color? lineColor = null,
        float lineWidth = 1f,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddLine(start.ToCorner(), end.ToCorner(), lineColor, lineWidth, lineStyle);


    /// <summary>
    /// Adds a straight line.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate of both ends, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="start">The start point, as OpenCV measures it.</param>
    /// <param name="end">The end point, as OpenCV measures it.</param>
    /// <param name="lineColor">The line colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The line width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="lineStyle">The line dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddLine(
        this OverlayManager overlays,
        Point2f start,
        Point2f end,
        Color? lineColor = null,
        float lineWidth = 1f,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddLine(start.ToPixelCornerPointF(), end.ToPixelCornerPointF(), lineColor, lineWidth, lineStyle);


    /// <summary>
    /// Adds a closed polygon, such as one contour from <c>Cv2.FindContours</c>.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate of every vertex, because OpenCV counts whole numbers as pixel centres.
    /// The points are copied, and fewer than three draw nothing.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="points">The vertices, as OpenCV measures them.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> or <paramref name="points"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddPolygon(
        this OverlayManager overlays,
        IEnumerable<Point> points,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        ArgumentNullException.ThrowIfNull(overlays);
        ArgumentNullException.ThrowIfNull(points);

        overlays.AddPolygon(points.Select(point => point.ToCorner()), lineColor, lineWidth, fillColor, lineStyle);
    }


    /// <summary>
    /// Adds a closed polygon.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate of every vertex, because OpenCV counts whole numbers as pixel centres.
    /// The points are copied, and fewer than three draw nothing.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="points">The vertices, as OpenCV measures them.</param>
    /// <param name="lineColor">The outline colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The outline width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="fillColor">The fill colour. Left transparent if not specified.</param>
    /// <param name="lineStyle">The outline dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> or <paramref name="points"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddPolygon(
        this OverlayManager overlays,
        IEnumerable<Point2f> points,
        Color? lineColor = null,
        float lineWidth = 1f,
        Color? fillColor = null,
        DashStyle lineStyle = DashStyle.Solid)
    {
        ArgumentNullException.ThrowIfNull(overlays);
        ArgumentNullException.ThrowIfNull(points);

        overlays.AddPolygon(points.Select(point => point.ToPixelCornerPointF()), lineColor, lineWidth, fillColor, lineStyle);
    }


    /// <summary>
    /// Adds a crosshair.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="centre">The centre, as OpenCV measures it.</param>
    /// <param name="length">The length of each arm, in device-independent units. Defaults to 10.</param>
    /// <param name="centreGap">The gap between the centre and each arm, in device-independent units. Defaults to 2.</param>
    /// <param name="lineColor">The line colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The line width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="lineStyle">The line dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddCrosshair(
        this OverlayManager overlays,
        Point centre,
        float length = 10f,
        float centreGap = 2f,
        Color? lineColor = null,
        float lineWidth = 1f,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddCrosshair(centre.ToCorner(), length, centreGap, lineColor, lineWidth, lineStyle);


    /// <summary>
    /// Adds a crosshair.
    /// </summary>
    /// <remarks>Half a pixel is added to each coordinate, because OpenCV counts whole numbers as pixel centres.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="centre">The centre, as OpenCV measures it.</param>
    /// <param name="length">The length of each arm, in device-independent units. Defaults to 10.</param>
    /// <param name="centreGap">The gap between the centre and each arm, in device-independent units. Defaults to 2.</param>
    /// <param name="lineColor">The line colour. Defaults to red if not specified.</param>
    /// <param name="lineWidth">The line width, in device-independent units. Defaults to 1; 0 is drawn as 1.</param>
    /// <param name="lineStyle">The line dash style. Defaults to solid.</param>
    /// <exception cref="ArgumentNullException"><paramref name="overlays"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The line width is negative or not a finite number.</exception>
    public static void AddCrosshair(
        this OverlayManager overlays,
        Point2f centre,
        float length = 10f,
        float centreGap = 2f,
        Color? lineColor = null,
        float lineWidth = 1f,
        DashStyle lineStyle = DashStyle.Solid)
        => NotNull(overlays).AddCrosshair(centre.ToPixelCornerPointF(), length, centreGap, lineColor, lineWidth, lineStyle);


    /// <summary>
    /// Adds a piece of text at a location on the image. For a caption box of readouts, use
    /// <see cref="OverlayManager.TextPanel"/> instead.
    /// </summary>
    /// <remarks>Half a pixel is not added: the location is where the text's top-left corner goes, not the centre of a pixel.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="text">The text to display.</param>
    /// <param name="location">The top-left corner of the text, in image coordinates.</param>
    /// <param name="color">The text colour. Defaults to red if not specified.</param>
    /// <param name="fontSize">The font size, in device-independent units rather than points: from 1 to 10,000. Defaults to 12.</param>
    /// <param name="fontName">The font name. Defaults to "Arial". A default font replaces one that is not installed.</param>
    /// <param name="fontStyle">The font style. Defaults to <see cref="FontStyle.Regular"/>.</param>
    /// <exception cref="ArgumentNullException">The manager, text or font name is null.</exception>
    /// <exception cref="ArgumentException">The font name is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The font size is not between 1 and 10,000.</exception>
    public static void AddText(
        this OverlayManager overlays,
        string text,
        Point location,
        Color? color = null,
        double fontSize = 12,
        string fontName = "Arial",
        FontStyle fontStyle = FontStyle.Regular)
        => NotNull(overlays).AddText(text, location.ToDrawingPoint(), color, fontSize, fontName, fontStyle);


    /// <summary>
    /// Adds a piece of text at a location on the image. For a caption box of readouts, use
    /// <see cref="OverlayManager.TextPanel"/> instead.
    /// </summary>
    /// <remarks>Half a pixel is not added: the location is where the text's top-left corner goes, not the centre of a pixel.</remarks>
    /// <param name="overlays">The overlay manager to add to.</param>
    /// <param name="text">The text to display.</param>
    /// <param name="location">The top-left corner of the text, in image coordinates.</param>
    /// <param name="color">The text colour. Defaults to red if not specified.</param>
    /// <param name="fontSize">The font size, in device-independent units rather than points: from 1 to 10,000. Defaults to 12.</param>
    /// <param name="fontName">The font name. Defaults to "Arial". A default font replaces one that is not installed.</param>
    /// <param name="fontStyle">The font style. Defaults to <see cref="FontStyle.Regular"/>.</param>
    /// <exception cref="ArgumentNullException">The manager, text or font name is null.</exception>
    /// <exception cref="ArgumentException">The font name is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The font size is not between 1 and 10,000.</exception>
    public static void AddText(
        this OverlayManager overlays,
        string text,
        Point2f location,
        Color? color = null,
        double fontSize = 12,
        string fontName = "Arial",
        FontStyle fontStyle = FontStyle.Regular)
        => NotNull(overlays).AddText(text, location.ToDrawingPointF(), color, fontSize, fontName, fontStyle);


    private static System.Drawing.PointF ToCorner(this Point point) => new Point2f(point.X, point.Y).ToPixelCornerPointF();


    private static OverlayManager NotNull(OverlayManager overlays)
    {
        ArgumentNullException.ThrowIfNull(overlays);
        return overlays;
    }
}

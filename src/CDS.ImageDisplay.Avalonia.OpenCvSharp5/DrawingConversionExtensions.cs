using OpenCvSharp;

namespace CDS.ImageDisplay.OpenCv;

/// <summary>
/// Conversions between OpenCvSharp geometry types and their <see cref="System.Drawing"/>
/// equivalents, for passing OpenCV results to the display and selections back to OpenCV.
/// </summary>
public static class DrawingConversionExtensions
{
    /// <summary>
    /// Half a pixel: the distance from the top-left corner of a pixel to its centre, on each axis.
    /// </summary>
    private const float HalfPixel = 0.5f;


    /// <summary>Converts an OpenCV <see cref="Rect"/> to a <see cref="System.Drawing.Rectangle"/>.</summary>
    /// <param name="rect">The rectangle to convert.</param>
    /// <returns>A rectangle with the same position and size.</returns>
    public static System.Drawing.Rectangle ToDrawingRectangle(this Rect rect)
        => new(rect.X, rect.Y, rect.Width, rect.Height);


    /// <summary>Converts a <see cref="System.Drawing.Rectangle"/> to an OpenCV <see cref="Rect"/>.</summary>
    /// <param name="rectangle">The rectangle to convert.</param>
    /// <returns>A rectangle with the same position and size.</returns>
    public static Rect ToOpenCvRect(this System.Drawing.Rectangle rectangle)
        => new(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);


    /// <summary>Converts an OpenCV <see cref="Rect2f"/> to a <see cref="System.Drawing.RectangleF"/>.</summary>
    /// <param name="rect">The rectangle to convert.</param>
    /// <returns>A rectangle with the same position and size.</returns>
    public static System.Drawing.RectangleF ToDrawingRectangleF(this Rect2f rect)
        => new(rect.X, rect.Y, rect.Width, rect.Height);


    /// <summary>Converts a <see cref="System.Drawing.RectangleF"/> to an OpenCV <see cref="Rect2f"/>.</summary>
    /// <param name="rectangle">The rectangle to convert.</param>
    /// <returns>A rectangle with the same position and size.</returns>
    public static Rect2f ToOpenCvRect2f(this System.Drawing.RectangleF rectangle)
        => new(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);


    /// <summary>Converts an OpenCV <see cref="Point"/> to a <see cref="System.Drawing.Point"/>.</summary>
    /// <param name="point">The point to convert.</param>
    /// <returns>A point with the same coordinates.</returns>
    public static System.Drawing.Point ToDrawingPoint(this Point point)
        => new(point.X, point.Y);


    /// <summary>Converts a <see cref="System.Drawing.Point"/> to an OpenCV <see cref="Point"/>.</summary>
    /// <param name="point">The point to convert.</param>
    /// <returns>A point with the same coordinates.</returns>
    public static Point ToOpenCvPoint(this System.Drawing.Point point)
        => new(point.X, point.Y);


    /// <summary>
    /// Converts a position from this library's pixel-corner convention to the OpenCV
    /// <see cref="Point"/> of the pixel that holds it, by rounding each coordinate down.
    /// </summary>
    /// <remarks>
    /// Nothing is shifted: the pixel whose top-left corner is (10, 10) holds every position from
    /// there up to, but not including, (11, 11), and OpenCV calls that pixel (10, 10). Do not get
    /// there through <see cref="ToPixelCentrePoint2f"/> and OpenCvSharp's own
    /// <c>Point2f.ToPoint()</c>, which drops the fraction: a position of 10.1 here is 9.6 to OpenCV,
    /// which <c>ToPoint()</c> makes 9, although the position is in pixel 10.
    /// </remarks>
    /// <param name="point">A position measured as this library does.</param>
    /// <returns>The pixel under the position.</returns>
    public static Point ToOpenCvPixel(this System.Drawing.PointF point)
        => new((int)MathF.Floor(point.X), (int)MathF.Floor(point.Y));


    /// <summary>
    /// Converts an OpenCV pixel to the position of its centre in this library's pixel-corner
    /// convention, by adding half a pixel to each coordinate.
    /// </summary>
    /// <remarks>The reverse is <see cref="ToOpenCvPixel"/>.</remarks>
    /// <param name="pixel">A pixel, as OpenCV numbers it.</param>
    /// <returns>The centre of the pixel, as this library measures it.</returns>
    public static System.Drawing.PointF ToPixelCornerPointF(this Point pixel)
        => new(pixel.X + HalfPixel, pixel.Y + HalfPixel);


    /// <summary>
    /// Converts an OpenCV <see cref="Point2f"/> to a <see cref="System.Drawing.PointF"/> without
    /// shifting it.
    /// </summary>
    /// <remarks>
    /// The numbers are copied as they are: there is no half-pixel shift. For a position that OpenCV
    /// measured from pixel centres, use <see cref="ToPixelCornerPointF(Point2f)"/> to place it on the
    /// display.
    /// </remarks>
    /// <param name="point">The point to convert.</param>
    /// <returns>A point with the same coordinates.</returns>
    internal static System.Drawing.PointF ToDrawingPointF(this Point2f point)
        => new(point.X, point.Y);


    /// <summary>
    /// Converts a <see cref="System.Drawing.PointF"/> to an OpenCV <see cref="Point2f"/> without
    /// shifting it.
    /// </summary>
    /// <remarks>
    /// The numbers are copied as they are: there is no half-pixel shift. To give a position on the
    /// display to OpenCV as one measured from pixel centres, use
    /// <see cref="ToPixelCentrePoint2f"/>.
    /// </remarks>
    /// <param name="point">The point to convert.</param>
    /// <returns>A point with the same coordinates.</returns>
    internal static Point2f ToOpenCvPoint2f(this System.Drawing.PointF point)
        => new(point.X, point.Y);


    /// <summary>
    /// Converts a position from OpenCV's pixel-centre convention to this library's pixel-corner
    /// convention, by adding half a pixel to each coordinate.
    /// </summary>
    /// <remarks>
    /// OpenCV counts whole numbers as pixel centres: (0, 0) is the middle of the top-left pixel.
    /// This library measures from the top-left corner of the top-left pixel, so the middle of that
    /// pixel is (0.5, 0.5). The reverse is <see cref="ToPixelCentrePoint2f"/>.
    /// </remarks>
    /// <param name="point">A position measured as OpenCV does.</param>
    /// <returns>The same place, as this library measures it.</returns>
    public static System.Drawing.PointF ToPixelCornerPointF(this Point2f point)
        => new(point.X + HalfPixel, point.Y + HalfPixel);


    /// <summary>
    /// Converts a position from this library's pixel-corner convention to OpenCV's pixel-centre
    /// convention, by subtracting half a pixel from each coordinate.
    /// </summary>
    /// <remarks>
    /// This library measures from the top-left corner of the top-left pixel, so the middle of that
    /// pixel is (0.5, 0.5). OpenCV counts whole numbers as pixel centres, so it calls the same place
    /// (0, 0). The reverse is <see cref="ToPixelCornerPointF(Point2f)"/>.
    /// </remarks>
    /// <param name="point">A position measured as this library does.</param>
    /// <returns>The same place, as OpenCV measures it.</returns>
    public static Point2f ToPixelCentrePoint2f(this System.Drawing.PointF point)
        => new(point.X - HalfPixel, point.Y - HalfPixel);


    /// <summary>
    /// Converts positions from this library's pixel-corner convention to OpenCV's pixel-centre
    /// convention, by subtracting half a pixel from each coordinate.
    /// </summary>
    /// <remarks>Each position is converted as <see cref="ToPixelCentrePoint2f"/> does.</remarks>
    /// <param name="points">Positions measured as this library does.</param>
    /// <returns>The same places, in the same order, as OpenCV measures them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="points"/> is <see langword="null"/>.</exception>
    public static Point2f[] ToPixelCentrePoint2fArray(this IEnumerable<System.Drawing.PointF> points)
    {
        if (points is null) { throw new ArgumentNullException(nameof(points)); }

        return points.Select(point => point.ToPixelCentrePoint2f()).ToArray();
    }


    /// <summary>
    /// Converts positions from OpenCV's pixel-centre convention to this library's pixel-corner
    /// convention, by adding half a pixel to each coordinate.
    /// </summary>
    /// <remarks>Each position is converted as <see cref="ToPixelCornerPointF(Point2f)"/> does.</remarks>
    /// <param name="points">Positions measured as OpenCV does.</param>
    /// <returns>The same places, in the same order, as this library measures them.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="points"/> is <see langword="null"/>.</exception>
    public static System.Drawing.PointF[] ToPixelCornerPointFArray(this IEnumerable<Point2f> points)
    {
        if (points is null) { throw new ArgumentNullException(nameof(points)); }

        return points.Select(point => point.ToPixelCornerPointF()).ToArray();
    }


    /// <summary>Converts an OpenCV <see cref="Size"/> to a <see cref="System.Drawing.Size"/>.</summary>
    /// <param name="size">The size to convert.</param>
    /// <returns>A size with the same width and height.</returns>
    public static System.Drawing.Size ToDrawingSize(this Size size)
        => new(size.Width, size.Height);


    /// <summary>Converts a <see cref="System.Drawing.Size"/> to an OpenCV <see cref="Size"/>.</summary>
    /// <param name="size">The size to convert.</param>
    /// <returns>A size with the same width and height.</returns>
    public static Size ToOpenCvSize(this System.Drawing.Size size)
        => new(size.Width, size.Height);
}

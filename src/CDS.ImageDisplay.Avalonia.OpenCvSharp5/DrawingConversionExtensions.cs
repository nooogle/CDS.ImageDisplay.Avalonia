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
    /// Converts an OpenCV <see cref="Point2f"/> to a <see cref="System.Drawing.PointF"/> without
    /// shifting it.
    /// </summary>
    /// <remarks>
    /// The numbers are copied as they are: there is no half-pixel shift. For a position that OpenCV
    /// measured from pixel centres, use <see cref="ToPixelCornerPointF"/> to place it on the
    /// display.
    /// </remarks>
    /// <param name="point">The point to convert.</param>
    /// <returns>A point with the same coordinates.</returns>
    public static System.Drawing.PointF ToDrawingPointF(this Point2f point)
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
    public static Point2f ToOpenCvPoint2f(this System.Drawing.PointF point)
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
    /// (0, 0). The reverse is <see cref="ToPixelCornerPointF"/>.
    /// </remarks>
    /// <param name="point">A position measured as this library does.</param>
    /// <returns>The same place, as OpenCV measures it.</returns>
    public static Point2f ToPixelCentrePoint2f(this System.Drawing.PointF point)
        => new(point.X - HalfPixel, point.Y - HalfPixel);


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

using AwesomeAssertions;
using CDS.ImageDisplay.OpenCv;
using OpenCvSharp;
using Point = OpenCvSharp.Point;
using PointF = System.Drawing.PointF;
using Rectangle = System.Drawing.Rectangle;
using RectangleF = System.Drawing.RectangleF;
using Size = OpenCvSharp.Size;

namespace CDS.ImageDisplay.Tests.OpenCv;

/// <summary>
/// Tests for <see cref="DrawingConversionExtensions"/>.
/// </summary>
[TestClass]
[TestCategory("OpenCv")]
public sealed class DrawingConversionExtensionsTests
{
    [TestMethod]
    public void RectConvertsBothWays()
    {
        var rect = new Rect(1, -2, 30, 40);

        rect.ToDrawingRectangle().Should().Be(new Rectangle(1, -2, 30, 40));
        rect.ToDrawingRectangle().ToOpenCvRect().Should().Be(rect);
    }


    [TestMethod]
    public void Rect2fConvertsBothWays()
    {
        var rect = new Rect2f(1.5f, -2.25f, 30.5f, 40.75f);

        rect.ToDrawingRectangleF().Should().Be(new RectangleF(1.5f, -2.25f, 30.5f, 40.75f));
        rect.ToDrawingRectangleF().ToOpenCvRect2f().Should().Be(rect);
    }


    [TestMethod]
    public void PointConvertsBothWays()
    {
        var point = new Point(7, -8);

        point.ToDrawingPoint().Should().Be(new System.Drawing.Point(7, -8));
        point.ToDrawingPoint().ToOpenCvPoint().Should().Be(point);
    }


    [TestMethod]
    public void Point2fConvertsBothWays()
    {
        var point = new Point2f(7.5f, -8.25f);

        point.ToDrawingPointF().Should().Be(new PointF(7.5f, -8.25f));
        point.ToDrawingPointF().ToOpenCvPoint2f().Should().Be(point);
    }


    [TestMethod]
    public void SizeConvertsBothWays()
    {
        var size = new Size(640, 480);

        size.ToDrawingSize().Should().Be(new System.Drawing.Size(640, 480));
        size.ToDrawingSize().ToOpenCvSize().Should().Be(size);
    }


    [TestMethod]
    public void PixelCentreConversion_RoundTrips()
    {
        var point = new Point2f(3, 4);

        point.ToPixelCornerPointF().Should().Be(new PointF(3.5f, 4.5f));
        point.ToPixelCornerPointF().ToPixelCentrePoint2f().Should().Be(point);
    }
}

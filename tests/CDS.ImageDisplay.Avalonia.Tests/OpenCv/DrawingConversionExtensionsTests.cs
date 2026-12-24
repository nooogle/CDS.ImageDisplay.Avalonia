using Avalonia.Headless;
using Avalonia.Input;
using AwesomeAssertions;
using CDS.ImageDisplay.OpenCv;
using CDS.ImageDisplay.Selection;
using CDS.ImageDisplay.Tests.Display;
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


    [TestMethod]
    public void ToOpenCvPixel_IsThePixelUnderThePosition()
    {
        new PointF(10.0f, 10.99f).ToOpenCvPixel().Should().Be(new Point(10, 10));
        new PointF(-0.1f, 0).ToOpenCvPixel().Should().Be(new Point(-1, 0));
        new PointF(MathF.BitDecrement(100), MathF.BitDecrement(100)).ToOpenCvPixel().Should().Be(new Point(99, 99));
    }


    [TestMethod]
    public void Pixel_ToCornerAndBack_IsUnchanged()
    {
        var pixel = new Point(3, 4);

        pixel.ToPixelCornerPointF().Should().Be(new PointF(3.5f, 4.5f));
        pixel.ToPixelCornerPointF().ToOpenCvPixel().Should().Be(pixel);
    }


    [TestMethod]
    public void Arrays_ShiftByHalfAPixel_BothWays()
    {
        PointF[] corners = [new(3.5f, 4.5f), new(10, 0)];
        Point2f[] centres = [new(3, 4), new(9.5f, -0.5f)];

        corners.ToPixelCentrePoint2fArray().Should().Equal(centres);
        centres.ToPixelCornerPointFArray().Should().Equal(corners);
    }


    [TestMethod]
    public void Arrays_Null_Throw()
    {
        Action toCentres = () => ((IEnumerable<PointF>)null!).ToPixelCentrePoint2fArray();
        Action toCorners = () => ((IEnumerable<Point2f>)null!).ToPixelCornerPointFArray();

        toCentres.Should().Throw<ArgumentNullException>().WithParameterName("points");
        toCorners.Should().Throw<ArgumentNullException>().WithParameterName("points");
    }


    [TestMethod]
    public Task RegionTool_Region_CropsAMat() => OnBlackImage(ImageMouseMode.Region, (host, image) =>
    {
        var block = new Rect(20, 30, 40, 25);
        Cv2.Rectangle(image, block, Scalar.White, -1);
        host.Panel.SetImage(image);
        host.Panel.RegionTool.Region = new Rectangle(20, 30, 40, 25);

        Rect? region = host.Panel.RegionTool.Region?.ToOpenCvRect();

        using var crop = new Mat(image, region!.Value);
        crop.Size().Should().Be(new Size(40, 25));
        Cv2.Mean(crop).Val0.Should().Be(255);
    });


    [TestMethod]
    public Task LineTool_Line_DrawnByOpenCv_CoversItsEnds() => OnBlackImage(ImageMouseMode.Line, (host, image) =>
    {
        // Late in pixels (20, 30) and (70, 60), where rounding to the nearest number would miss them.
        var from = new Avalonia.Point(41.8, 61.8);
        var to = new Avalonia.Point(141.8, 121.8);
        host.Window.MouseDown(from, MouseButton.Left);
        host.Window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        host.Window.MouseUp(to, MouseButton.Left);
        host.Settle();

        ImageLine line = host.Panel.LineTool.Line!.Value;
        Cv2.Line(image, line.Start.ToOpenCvPixel(), line.End.ToOpenCvPixel(), Scalar.White);

        image.At<byte>(30, 20).Should().Be(255);
        image.At<byte>(60, 70).Should().Be(255);
    });


    [TestMethod]
    public Task PointsTool_ClickedPixelCentres_AreWholeForOpenCv() => OnBlackImage(ImageMouseMode.Points, (host, _) =>
    {
        // The centres of pixels (20, 30) and (70, 10).
        foreach (var centre in new Avalonia.Point[] { new(41, 61), new(141, 21) })
        {
            host.Window.MouseDown(centre, MouseButton.Left);
            host.Window.MouseUp(centre, MouseButton.Left);
            host.Settle();
        }

        Point2f[] points = host.Panel.PointsTool.Points.ToPixelCentrePoint2fArray();

        points.Should().HaveCount(2);
        points[0].X.Should().BeApproximately(20, 0.01f);
        points[0].Y.Should().BeApproximately(30, 0.01f);
        points[1].X.Should().BeApproximately(70, 0.01f);
        points[1].Y.Should().BeApproximately(10, 0.01f);
    });


    /// <summary>
    /// Runs a test on a black 100 × 100 image filling a 200 × 200 panel, so one image pixel is two units.
    /// </summary>
    private static Task OnBlackImage(ImageMouseMode mode, Action<PanelHost, Mat> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var image = new Mat(100, 100, MatType.CV_8UC1, Scalar.Black);
        using var host = new PanelHost(200, 200, 1);
        host.Panel.MouseMode = mode;
        host.Panel.SetImage(image);
        host.Settle();

        test(host, image);
        return Task.CompletedTask;
    });
}

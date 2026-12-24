using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Tests.Display;
using OpenCvSharp;
using Color = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Tests.OpenCv;

/// <summary>
/// Tests for drawing OpenCV geometry with the overlay manager. A 20 × 20 black image in a 200 × 200 window at
/// scale 1 is fitted at zoom 10, so half an image pixel is five screen pixels.
/// </summary>
[TestClass]
[TestCategory("OpenCv")]
public sealed class OverlayManagerExtensionsTests
{
    private const int PanelSize = 200;
    private const int ImageSize = 20;

    private static readonly Color s_line = Color.FromArgb(255, 0, 255, 0);
    private static readonly Color s_fill = Color.FromArgb(255, 0, 0, 255);


    [TestMethod]
    [DataRow("Rectangle Rect")]
    [DataRow("Rectangle Rect2f")]
    [DataRow("Circle Point")]
    [DataRow("Circle Point2f")]
    [DataRow("Ellipse RotatedRect")]
    [DataRow("RotatedRectangle RotatedRect")]
    [DataRow("Line Point")]
    [DataRow("Line Point2f")]
    [DataRow("Polygon Point")]
    [DataRow("Polygon Point2f")]
    [DataRow("Crosshair Point")]
    [DataRow("Crosshair Point2f")]
    [DataRow("Text Point")]
    [DataRow("Text Point2f")]
    public Task Overload_DrawsAsTheCoreCall(string overload) => HeadlessTestSession.RunAsync(() =>
    {
        (Action<OverlayManager> openCv, Action<OverlayManager> core) = GetCalls(overload);

        Color[] actual = Render(openCv);
        Color[] expected = Render(core);

        expected.Should().Contain(pixel => pixel.ToArgb() != Color.Black.ToArgb(), "something must be drawn");
        actual.SequenceEqual(expected).Should().BeTrue("{0} must draw exactly what the core call does", overload);
        return Task.CompletedTask;
    });


    [TestMethod]
    public void NullManager_Throws()
    {
        OverlayManager overlays = null!;
        var point = new Point(3, 4);
        var point2f = new Point2f(3, 4);
        var box = new RotatedRect(point2f, new Size2f(8, 4), 30);

        Action[] calls =
        [
            () => overlays.AddRectangle(new Rect(3, 4, 8, 6)),
            () => overlays.AddRectangle(new Rect2f(3, 4, 8, 6)),
            () => overlays.AddCircle(point, 4),
            () => overlays.AddCircle(point2f, 4),
            () => overlays.AddEllipse(box),
            () => overlays.AddRotatedRectangle(box),
            () => overlays.AddLine(point, point),
            () => overlays.AddLine(point2f, point2f),
            () => overlays.AddPolygon(new[] { point }),
            () => overlays.AddPolygon(new[] { point2f }),
            () => overlays.AddCrosshair(point),
            () => overlays.AddCrosshair(point2f),
            () => overlays.AddText("A", point),
            () => overlays.AddText("A", point2f),
        ];

        foreach (Action call in calls)
        {
            call.Should().Throw<ArgumentNullException>().WithParameterName("overlays");
        }
    }


    [TestMethod]
    public Task NullPoints_Throws() => HeadlessTestSession.RunAsync(() =>
    {
        OverlayManager overlays = new BitmapDisplayPanel().Overlays;
        IEnumerable<Point> points = null!;
        IEnumerable<Point2f> points2f = null!;

        Action addPoints = () => overlays.AddPolygon(points);
        Action addPoints2f = () => overlays.AddPolygon(points2f);

        addPoints.Should().Throw<ArgumentNullException>().WithParameterName("points");
        addPoints2f.Should().Throw<ArgumentNullException>().WithParameterName("points");
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task FilledContour_CoversItsPixels() => HeadlessTestSession.RunAsync(() =>
    {
        // Columns 5 to 9 and rows 6 to 10 are set.
        using var mask = new Mat(ImageSize, ImageSize, MatType.CV_8UC1, new Scalar(0));
        using (var square = new Mat(mask, new Rect(5, 6, 5, 5)))
        {
            square.SetTo(new Scalar(255));
        }

        Cv2.FindContours(
            mask, out Point[][] contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
        contours.Should().ContainSingle();
        contours[0].Should().BeEquivalentTo([new Point(5, 6), new Point(9, 6), new Point(9, 10), new Point(5, 10)]);

        using var host = CreateHost();
        host.Panel.Overlays.AddPolygon(contours[0], s_line, lineWidth: 2);
        host.Settle();

        // The centres of the corner pixels are at x = 55 and 95 and y = 65 and 105 on screen. A line two wide
        // fills one screen pixel on each side of those.
        foreach (int offset in new[] { -1, 0 })
        {
            host.FramePixel(55 + offset, 85).Should().Be(s_line, "the left edge");
            host.FramePixel(95 + offset, 85).Should().Be(s_line, "the right edge");
            host.FramePixel(75, 65 + offset).Should().Be(s_line, "the top edge");
            host.FramePixel(75, 105 + offset).Should().Be(s_line, "the bottom edge");
        }

        foreach ((int x, int y) in new[] { (53, 85), (56, 85), (93, 85), (96, 85), (75, 63), (75, 66), (75, 103), (75, 106) })
        {
            host.FramePixel(x, y).Should().Be(Color.FromArgb(255, 0, 0, 0), "{0}, {1} is beside the line", x, y);
        }

        return Task.CompletedTask;
    });


    // Every optional argument differs from its default, so that dropping one shows.
    private static (Action<OverlayManager> OpenCv, Action<OverlayManager> Core) GetCalls(string overload)
    {
        // Where OpenCV's (3, 4) is for the core, which measures from pixel corners.
        var centre = new PointF(3.5f, 4.5f);
        var end = new PointF(12.5f, 9.5f);
        PointF[] corners = [centre, new(12.5f, 5.5f), new(6.5f, 12.5f)];

        // The same for (3.25, 4.75) and others that are not whole, so that rounding one shows.
        var centre2f = new PointF(3.75f, 5.25f);
        var end2f = new PointF(12.75f, 10.25f);
        PointF[] corners2f = [centre2f, new(12.75f, 6.25f), new(7.25f, 12.75f)];
        var box = new RotatedRect(new Point2f(3.25f, 4.75f), new Size2f(8.25f, 4.75f), 30.5f);
        var rectangle = new RectangleF(3, 4, 8, 6);
        var rectangle2f = new RectangleF(3.25f, 4.75f, 8.25f, 6.25f);
        var corner = new PointF(3, 4);
        var corner2f = new PointF(3.25f, 4.75f);
        const DashStyle dash = DashStyle.Dash;
        const FontStyle style = FontStyle.Bold | FontStyle.Underline;

        return overload switch
        {
            "Rectangle Rect" => (
                o => o.AddRectangle(new Rect(3, 4, 8, 6), s_line, 3, s_fill, dash),
                o => o.AddRectangle(rectangle, s_line, 3, s_fill, dash)),
            "Rectangle Rect2f" => (
                o => o.AddRectangle(new Rect2f(3.25f, 4.75f, 8.25f, 6.25f), s_line, 3, s_fill, dash),
                o => o.AddRectangle(rectangle2f, s_line, 3, s_fill, dash)),
            "Circle Point" => (
                o => o.AddCircle(new Point(3, 4), 4, s_line, 3, s_fill, dash),
                o => o.AddCircle(centre, 4, s_line, 3, s_fill, dash)),
            "Circle Point2f" => (
                o => o.AddCircle(new Point2f(3.25f, 4.75f), 4, s_line, 3, s_fill, dash),
                o => o.AddCircle(centre2f, 4, s_line, 3, s_fill, dash)),
            "Ellipse RotatedRect" => (
                o => o.AddEllipse(box, s_line, 3, s_fill, dash),
                o => o.AddEllipse(centre2f, 8.25f, 4.75f, 30.5f, s_line, 3, s_fill, dash)),
            "RotatedRectangle RotatedRect" => (
                o => o.AddRotatedRectangle(box, s_line, 3, s_fill, dash),
                o => o.AddRotatedRectangle(centre2f, 8.25f, 4.75f, 30.5f, s_line, 3, s_fill, dash)),
            "Line Point" => (
                o => o.AddLine(new Point(3, 4), new Point(12, 9), s_line, 3, dash),
                o => o.AddLine(centre, end, s_line, 3, dash)),
            "Line Point2f" => (
                o => o.AddLine(new Point2f(3.25f, 4.75f), new Point2f(12.25f, 9.75f), s_line, 3, dash),
                o => o.AddLine(centre2f, end2f, s_line, 3, dash)),
            "Polygon Point" => (
                o => o.AddPolygon([new Point(3, 4), new Point(12, 5), new Point(6, 12)], s_line, 3, s_fill, dash),
                o => o.AddPolygon(corners, s_line, 3, s_fill, dash)),
            "Polygon Point2f" => (
                o => o.AddPolygon(
                    [new Point2f(3.25f, 4.75f), new Point2f(12.25f, 5.75f), new Point2f(6.75f, 12.25f)], s_line, 3, s_fill, dash),
                o => o.AddPolygon(corners2f, s_line, 3, s_fill, dash)),
            "Crosshair Point" => (
                o => o.AddCrosshair(new Point(3, 4), 20, 5, s_line, 3, dash),
                o => o.AddCrosshair(centre, 20, 5, s_line, 3, dash)),
            "Crosshair Point2f" => (
                o => o.AddCrosshair(new Point2f(3.25f, 4.75f), 20, 5, s_line, 3, dash),
                o => o.AddCrosshair(centre2f, 20, 5, s_line, 3, dash)),
            "Text Point" => (
                o => o.AddText("Ab", new Point(3, 4), s_line, 30.5, "Courier New", style),
                o => o.AddText("Ab", corner, s_line, 30.5, "Courier New", style)),
            "Text Point2f" => (
                o => o.AddText("Ab", new Point2f(3.25f, 4.75f), s_line, 30.5, "Courier New", style),
                o => o.AddText("Ab", corner2f, s_line, 30.5, "Courier New", style)),
            _ => throw new ArgumentOutOfRangeException(nameof(overload), overload, "Unknown overload."),
        };
    }


    private static PanelHost CreateHost()
    {
        var host = new PanelHost(PanelSize, PanelSize, 1);
        using var black = new Mat(ImageSize, ImageSize, MatType.CV_8UC1, new Scalar(0));
        host.Panel.SetImage(black);
        host.Settle();
        return host;
    }


    private static Color[] Render(Action<OverlayManager> add)
    {
        using PanelHost host = CreateHost();
        add(host.Panel.Overlays);
        host.Settle();

        var pixels = new Color[PanelSize * PanelSize];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = host.FramePixel(i % PanelSize, i / PanelSize);
        }

        return pixels;
    }
}

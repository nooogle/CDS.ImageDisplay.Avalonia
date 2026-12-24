using AwesomeAssertions;
using CDS.ImageDisplay.Demo;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;
using CDS.ImageDisplay.Tests.Display;
using OpenCvSharp;
using Point = Avalonia.Point;

namespace CDS.ImageDisplay.Tests.Demo;

/// <summary>
/// Tests of what the demo app draws with the paint hooks.
/// </summary>
[TestClass]
[TestCategory("Demo")]
public sealed class DemoOverlaysTests
{
    [TestMethod]
    [DataRow(1.0, 1)]
    [DataRow(1.25, 1)]
    [DataRow(1.5, 2)]
    [DataRow(1.75, 2)]
    [DataRow(2.0, 2)]
    public Task PaintGrid_LinesAreAllTheSamePhysicalWidth(double scale, int expectedWidth) => HeadlessTestSession.RunAsync(() =>
    {
        const int side = 331; // The lines are 33.1 units apart, so they fall on different parts of a pixel.
        using var host = new PanelHost(side, side, scale);
        using var black = new Mat(1000, 1000, MatType.CV_8UC1, new Scalar(0));
        host.Panel.SetImage(black);
        host.Panel.PaintOver += DemoOverlays.PaintGrid;
        host.Settle();

        // Halfway between the first two lines in each direction.
        Point between = host.Panel.MapImageToDisplay(new System.Drawing.PointF(150, 150), DisplayPixelAlign.TopLeft);
        int across = (int)(between.X * scale);
        int down = (int)(between.Y * scale);
        int length = (int)(side * scale);

        LineWidths(length, x => host.FramePixel(x, down).R).Should().Equal(Enumerable.Repeat(expectedWidth, 9));
        LineWidths(length, y => host.FramePixel(across, y).R).Should().Equal(Enumerable.Repeat(expectedWidth, 9));
        return Task.CompletedTask;
    });


    // The widths of the runs of pixels that are not black. Each must be equally bright.
    private static List<int> LineWidths(int length, Func<int, byte> level)
    {
        var widths = new List<int>();
        bool inLine = false;

        for (int i = 0; i < length; i++)
        {
            byte value = level(i);
            bool isLine = value != 0;
            if (isLine) { value.Should().BeInRange(126, 129, "a line covers whole pixels, and is half white"); }
            if (isLine && !inLine) { widths.Add(0); }
            if (isLine) { widths[^1]++; }
            inLine = isLine;
        }

        return widths;
    }
}

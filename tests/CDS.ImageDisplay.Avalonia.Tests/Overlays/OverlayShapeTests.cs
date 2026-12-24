using AwesomeAssertions;
using CDS.ImageDisplay.Overlays;
using Color = System.Drawing.Color;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Tests.Overlays;

/// <summary>
/// Tests of the pixels that each overlay shape draws.
/// </summary>
[TestClass]
[TestCategory("Overlays")]
public sealed class OverlayShapeTests
{
    private static readonly OverlayMapping s_identity = new(default, 1, 1);
    private static readonly LineStyle s_redLine = new(Color.Red, 1, DashStyle.Solid);
    private static readonly PointF s_middle = new(50, 50);

    private static readonly Color s_black = Color.FromArgb(0, 0, 0);
    private static readonly Color s_red = Color.FromArgb(255, 0, 0);
    private static readonly Color s_blue = Color.FromArgb(0, 0, 255);


    [TestMethod]
    public Task Rectangle_WholeCoordinates_HasSharpEdges() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new RectangleShape(new RectangleF(10, 10, 20, 20), s_redLine, Fill: null));

        ShouldAllBe(pixels, s_red, (10, 15), (30, 15), (15, 10), (15, 30));
        ShouldAllBe(pixels, s_black, (9, 15), (11, 15), (29, 15), (31, 15));
    });


    [TestMethod]
    [DataRow(-20f, 20f)]
    [DataRow(20f, -20f)]
    public Task Rectangle_NegativeSize_IsNotDrawn(float width, float height) => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new RectangleShape(new RectangleF(50, 50, width, height), s_redLine, Color.Blue));

        DrawnPixels(pixels).Should().BeEmpty();
    });


    [TestMethod]
    public Task Circle_IsCentredOnItsPosition() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new CircleShape(s_middle, 20, s_redLine with { Width = 2 }, Fill: null));

        foreach (int y in new[] { 49, 50 })
        {
            foreach (int x in new[] { 29, 30, 69, 70 })
            {
                pixels[x, y].Should().NotBe(s_black, $"({x}, {y}) is on the outline");
            }
        }

        ShouldAllBe(pixels, s_black, (50, 50));
    });


    [TestMethod]
    public Task Ellipse_Angle90_SwapsTheAxes() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new EllipseShape(s_middle, 60, 20, 90, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (50, 25));
        ShouldAllBe(pixels, s_black, (25, 50));
    });


    [TestMethod]
    public Task RotatedRectangle_PositiveAngle_TurnsClockwise() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new RotatedRectangleShape(s_middle, 60, 20, 30, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (71, 62));
        ShouldAllBe(pixels, s_black, (71, 37));
    });


    [TestMethod]
    [DataRow(360f)]
    [DataRow(-360f)]
    [DataRow(1000f)]
    public Task Donut_FullSweep_IsARingWithNoSeam(float sweep) => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new DonutShape(s_middle, 30, 30, 10, 0, sweep, 0, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (80, 50), (50, 20));
        ShouldAllBe(pixels, s_black, (50, 50));
    });


    [TestMethod]
    [DataRow(0f, 90f)]
    [DataRow(90f, -90f)]
    [DataRow(360f, 90f)]
    public Task Donut_Slice_RunsClockwiseFromTheXAxis(float start, float sweep) => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new DonutShape(s_middle, 30, 30, 10, start, sweep, 0, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (71, 71));
        ShouldAllBe(pixels, s_black, (28, 28), (71, 28), (28, 71));
    });


    [TestMethod]
    public Task Donut_LargeSlice_LeavesOnlyTheRestOfTheTurnEmpty() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new DonutShape(s_middle, 30, 30, 10, 0, 270, 0, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (71, 71), (28, 71), (28, 28));
        ShouldAllBe(pixels, s_black, (71, 28), (50, 50));
    });


    [TestMethod]
    public Task Donut_SliceOfAnEllipse_UsesTrueAngles() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new DonutShape(s_middle, 40, 20, 10, 0, 45, 0, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (70, 67));
        ShouldAllBe(pixels, s_black, (65, 68));
    });


    [TestMethod]
    public Task Donut_ThickerThanItsRadius_IsFilledToTheCentre() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new DonutShape(s_middle, 10, 10, 30, 0, 360, 0, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (50, 50));
    });


    [TestMethod]
    public Task Donut_SliceThickerThanItsRadius_ReachesTheCentre() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new DonutShape(s_middle, 10, 10, 30, 0, 90, 0, s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (52, 52), (60, 60));
        ShouldAllBe(pixels, s_black, (47, 47), (52, 47), (47, 52));
    });


    [TestMethod]
    public Task Line_Horizontal_IsOneSharpRow() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new LineShape(new PointF(10, 50), new PointF(60, 50), s_redLine));

        ShouldAllBe(pixels, s_red, (30, 50));
        ShouldAllBe(pixels, s_black, (30, 49), (30, 51));
    });


    [TestMethod]
    public Task Line_Vertical_IsOneSharpColumn() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new LineShape(new PointF(50, 10), new PointF(50, 60), s_redLine));

        ShouldAllBe(pixels, s_red, (50, 30));
        ShouldAllBe(pixels, s_black, (49, 30), (51, 30));
    });


    [TestMethod]
    [DataRow(DashStyle.Solid, "####################")]
    [DataRow(DashStyle.Dash, "######..######..####")]
    [DataRow(DashStyle.Dot, "##..##..##..##..##..")]
    [DataRow(DashStyle.DashDot, "######..##..######..")]
    [DataRow(DashStyle.DashDotDot, "######..##..##..####")]
    public Task Line_DashStyle_MatchesWinForms(DashStyle dashStyle, string expected) => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new LineShape(new PointF(10, 50), new PointF(90, 50), new LineStyle(Color.Red, 2, dashStyle)));

        string actual = string.Concat(Enumerable.Range(10, 20).Select(x => pixels[x, 50] == s_black ? '.' : '#'));
        actual.Should().Be(expected);
    });


    [TestMethod]
    public Task Polygon_TwoPoints_IsNotDrawn() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new PolygonShape([new PointF(10, 10), new PointF(90, 90)], s_redLine, Color.Blue));

        DrawnPixels(pixels).Should().BeEmpty();
    });


    [TestMethod]
    public Task Polygon_ThreePoints_IsFilled() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity,
            new PolygonShape([new PointF(10, 10), new PointF(90, 10), new PointF(10, 90)], s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (30, 30));
        ShouldAllBe(pixels, s_black, (70, 70));

        // The outline is closed: the last side joins the last point to the first.
        pixels[10, 50].Should().NotBe(s_blue).And.NotBe(s_black);
    });


    [TestMethod]
    public Task Crosshair_LeavesAGapAtItsCentre() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            s_identity, new CrosshairShape(new PointF(50.5f, 50.5f), 10, 2, s_redLine));

        ShouldBeTheExpectedCrosshair(pixels);
    });


    [TestMethod]
    public Task Crosshair_ScaledMapping_KeepsItsSize() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            new OverlayMapping(default, 10, 1), new CrosshairShape(new PointF(5.05f, 5.05f), 10, 2, s_redLine));

        ShouldBeTheExpectedCrosshair(pixels);
    });


    [TestMethod]
    public Task Mapping_MovesAndScalesPositions() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(
            new OverlayMapping(new Avalonia.Point(10, 20), 2, 1),
            new RectangleShape(new RectangleF(5, 5, 10, 10), s_redLine, Color.Blue));

        ShouldAllBe(pixels, s_blue, (25, 35));
        ShouldAllBe(pixels, s_black, (15, 35), (45, 35));
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Line_AtAnyScreenScale_CoversWholePixels(double renderScaling) => OnHeadlessThread(() =>
    {
        // Two units is 2, 3 or 4 physical pixels.
        foreach (float y in new[] { 20f, 20.3f, 20.5f, 20.9f })
        {
            Color[,] pixels = ShapeCanvas.Draw(
                new OverlayMapping(default, 1, renderScaling),
                new LineShape(new PointF(10, y), new PointF(40, y), s_redLine with { Width = 2 }));

            Color[] column = [.. Enumerable.Range(0, ShapeCanvas.Size).Select(row => pixels[30, row]).Where(c => c != s_black)];
            column.Should().HaveCount((int)(2 * renderScaling)).And.OnlyContain(c => c == s_red, $"y is {y}");
        }
    });


    [TestMethod]
    public Task Text_StartsAtItsLocation() => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(s_identity, Text("H"));

        (int X, int Y)[] drawn = DrawnPixels(pixels);
        drawn.Should().NotBeEmpty();
        drawn.Min(p => p.X).Should().BeGreaterThanOrEqualTo(20);
        drawn.Min(p => p.Y).Should().BeGreaterThanOrEqualTo(20);
    });


    // An exception while drawing would stop the window from drawing at all, so no name may cause one.
    [TestMethod]
    [DataRow("No Such Font")]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow(",")]
    [DataRow("#")]
    [DataRow("No#Such")]
    [DataRow("a#b#c")]
    [DataRow("a:b#c")]
    [DataRow("avares://NoSuchAssembly/Fonts#Font")]
    [DataRow("http://#x")]
    [DataRow("fonts:NoSuch#Font")]
    public Task Text_UnknownFont_IsStillDrawn(string fontName) => OnHeadlessThread(() =>
    {
        Color[,] pixels = ShapeCanvas.Draw(s_identity, Text("H") with { FontName = fontName });

        DrawnPixels(pixels).Should().NotBeEmpty();
    });


    [TestMethod]
    [DataRow(FontStyle.Bold)]
    [DataRow(FontStyle.Italic)]
    [DataRow(FontStyle.Underline)]
    [DataRow(FontStyle.Strikeout)]
    public Task Text_FontStyle_ChangesTheDrawing(FontStyle fontStyle) => OnHeadlessThread(() =>
    {
        (int X, int Y)[] regular = DrawnPixels(ShapeCanvas.Draw(s_identity, Text("H")));
        (int X, int Y)[] styled = DrawnPixels(ShapeCanvas.Draw(s_identity, Text("H") with { FontStyle = fontStyle }));

        styled.Should().NotBeEmpty().And.NotBeEquivalentTo(regular);
    });


    [TestMethod]
    public Task NonFinite_PositionOrSize_IsNotDrawn() => OnHeadlessThread(() =>
    {
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            foreach (OverlayShape shape in ShapesWithOneBadPositionOrSize(bad).Concat(ShapesWithAnotherBadValue(bad)))
            {
                DrawnPixels(ShapeCanvas.Draw(s_identity, shape)).Should().BeEmpty($"{shape} is not finite");
            }
        }
    });


    [TestMethod]
    public Task NonFinite_OnlyAfterMapping_IsNotDrawn() => OnHeadlessThread(() =>
    {
        // Finite as given, but too large for the renderer's single precision once scaled.
        var mapping = new OverlayMapping(default, 10, 1);

        foreach (OverlayShape shape in ShapesWithOneBadPositionOrSize(float.MaxValue))
        {
            DrawnPixels(ShapeCanvas.Draw(mapping, shape)).Should().BeEmpty($"{shape} overflows");
        }
    });


    private static IEnumerable<OverlayShape> ShapesWithOneBadPositionOrSize(float bad)
    {
        PointF[] badPoints = [new(bad, 50), new(50, bad)];

        yield return new RectangleShape(new RectangleF(bad, 10, 20, 20), s_redLine, Color.Blue);
        yield return new RectangleShape(new RectangleF(10, bad, 20, 20), s_redLine, Color.Blue);
        yield return new RectangleShape(new RectangleF(10, 10, bad, 20), s_redLine, Color.Blue);
        yield return new RectangleShape(new RectangleF(10, 10, 20, bad), s_redLine, Color.Blue);
        yield return new CircleShape(s_middle, bad, s_redLine, Color.Blue);
        yield return new EllipseShape(s_middle, bad, 20, 0, s_redLine, Color.Blue);
        yield return new EllipseShape(s_middle, 20, bad, 0, s_redLine, Color.Blue);
        yield return new RotatedRectangleShape(s_middle, bad, 20, 0, s_redLine, Color.Blue);
        yield return new RotatedRectangleShape(s_middle, 20, bad, 0, s_redLine, Color.Blue);

        foreach (float sweep in new[] { 90f, 360f })
        {
            yield return new DonutShape(s_middle, bad, 30, 10, 0, sweep, 0, s_redLine, Color.Blue);
            yield return new DonutShape(s_middle, 30, bad, 10, 0, sweep, 0, s_redLine, Color.Blue);
            yield return new DonutShape(s_middle, 30, 30, bad, 0, sweep, 0, s_redLine, Color.Blue);
        }

        foreach (PointF point in badPoints)
        {
            yield return new CircleShape(point, 20, s_redLine, Color.Blue);
            yield return new EllipseShape(point, 60, 20, 0, s_redLine, Color.Blue);
            yield return new RotatedRectangleShape(point, 60, 20, 0, s_redLine, Color.Blue);
            yield return new DonutShape(point, 30, 30, 10, 0, 90, 0, s_redLine, Color.Blue);
            yield return new DonutShape(point, 30, 30, 10, 0, 360, 0, s_redLine, Color.Blue);
            yield return new LineShape(point, s_middle, s_redLine);
            yield return new LineShape(s_middle, point, s_redLine);
            yield return new PolygonShape([new PointF(10, 10), new PointF(90, 10), point], s_redLine, Color.Blue);
            yield return new CrosshairShape(point, 10, 2, s_redLine);
            yield return Text("H") with { Location = point };
        }
    }


    // Angles, and sizes that do not follow the image.
    private static IEnumerable<OverlayShape> ShapesWithAnotherBadValue(float bad)
    {
        LineStyle badLine = s_redLine with { Width = bad };

        yield return new EllipseShape(s_middle, 60, 20, bad, s_redLine, Color.Blue);
        yield return new RotatedRectangleShape(s_middle, 60, 20, bad, s_redLine, Color.Blue);
        yield return new DonutShape(s_middle, 30, 30, 10, bad, 90, 0, s_redLine, Color.Blue);
        yield return new DonutShape(s_middle, 30, 30, 10, 0, bad, 0, s_redLine, Color.Blue);
        yield return new DonutShape(s_middle, 30, 30, 10, 0, 90, bad, s_redLine, Color.Blue);
        yield return new DonutShape(s_middle, 30, 30, 10, 0, 360, bad, s_redLine, Color.Blue);
        yield return new CrosshairShape(s_middle, bad, 2, s_redLine);
        yield return new CrosshairShape(s_middle, 10, bad, s_redLine);
        yield return Text("H") with { FontSize = bad };

        yield return new RectangleShape(new RectangleF(10, 10, 20, 20), badLine, Color.Blue);
        yield return new CircleShape(s_middle, 20, badLine, Color.Blue);
        yield return new EllipseShape(s_middle, 60, 20, 0, badLine, Color.Blue);
        yield return new RotatedRectangleShape(s_middle, 60, 20, 0, badLine, Color.Blue);
        yield return new DonutShape(s_middle, 30, 30, 10, 0, 90, 0, badLine, Color.Blue);
        yield return new LineShape(new PointF(10, 10), s_middle, badLine);
        yield return new PolygonShape([new PointF(10, 10), new PointF(90, 10), s_middle], badLine, Color.Blue);
        yield return new CrosshairShape(s_middle, 10, 2, badLine);
    }


    private static TextShape Text(string text) =>
        new(text, new PointF(20, 20), Color.Red, 24, "Arial", FontStyle.Regular);


    private static void ShouldBeTheExpectedCrosshair(Color[,] pixels)
    {
        ShouldAllBe(pixels, s_red, (43, 50), (57, 50), (50, 43), (50, 57));
        ShouldAllBe(pixels, s_black, (50, 50), (36, 50), (64, 50));
    }


    private static void ShouldAllBe(Color[,] pixels, Color expected, params (int X, int Y)[] positions)
    {
        foreach ((int x, int y) in positions)
        {
            pixels[x, y].Should().Be(expected, $"that is the colour at ({x}, {y})");
        }
    }


    private static (int X, int Y)[] DrawnPixels(Color[,] pixels) =>
    [
        .. from x in Enumerable.Range(0, ShapeCanvas.Size)
           from y in Enumerable.Range(0, ShapeCanvas.Size)
           where pixels[x, y] != s_black
           select (x, y),
    ];


    private static Task OnHeadlessThread(Action test) => HeadlessTestSession.RunAsync(() =>
    {
        test();
        return Task.CompletedTask;
    });
}

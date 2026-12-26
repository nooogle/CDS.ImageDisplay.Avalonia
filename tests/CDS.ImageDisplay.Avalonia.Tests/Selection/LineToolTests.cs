using System.Diagnostics;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Selection;
using CDS.ImageDisplay.Tests.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;

namespace CDS.ImageDisplay.Tests.Selection;

/// <summary>
/// Tests of <see cref="LineTool"/>: what is kept, what is drawn, and drawing and moving the line by hand.
/// </summary>
/// <remarks>
/// Unless a test says otherwise, a black 100 × 100 image fills a 200 × 200 panel, at two units per image pixel,
/// and the mode is <see cref="ImageMouseMode.Line"/>. <see cref="s_line"/> runs from (20, 40) to (120, 140) on
/// the panel.
/// </remarks>
[TestClass]
[TestCategory("Selection")]
public sealed class LineToolTests
{
    private const int PanelSide = 200;

    private static readonly ImageLine s_line = new(new PointF(10, 20), new PointF(60, 70));

    // A drag that starts off s_line, and the line it draws.
    private static readonly Point s_from = new(141, 21);
    private static readonly Point s_to = new(181, 61);
    private static readonly ImageLine s_drawn = new(new PointF(70.5f, 10.5f), new PointF(90.5f, 30.5f));

    private static readonly Color s_black = Color.FromArgb(0, 0, 0);
    private static readonly Color s_lineColor = Color.FromArgb(Color.DeepSkyBlue.ToArgb());


    [TestMethod]
    public Task Line_SetBeforeAnyImage_SurvivesUntilTheImageArrives() => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, 1);
        host.Panel.MouseMode = ImageMouseMode.Line;
        host.Panel.LineTool.Line = s_line;
        host.Panel.LineTool.Line.Should().Be(s_line);

        SetImage(host.Panel, 100, 80);
        host.Settle();

        host.Panel.LineTool.Line.Should().Be(s_line);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task Line_Clear_LeavesNoLine() => WithLine(host =>
    {
        host.Panel.LineTool.Clear();

        host.Panel.LineTool.Line.Should().BeNull();
    });


    [TestMethod]
    public Task Line_ClippedByASmallerImage_DoesNotRaiseLineChanged() => OnPanel(host =>
    {
        host.Panel.LineTool.Line = new ImageLine(new PointF(5, 6), new PointF(90, 70));
        Log log = Listen(host);

        SetImage(host.Panel, 50, 40);
        host.Settle();

        host.Panel.LineTool.Line.Should().Be(
            new ImageLine(new PointF(5, 6), new PointF(MathF.BitDecrement(50), MathF.BitDecrement(40))));
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Line_SetBeyondTheImage_HasEachEndLimited() => OnPanel(host =>
    {
        host.Panel.LineTool.Line = new ImageLine(new PointF(-5, 30), new PointF(40, 500));

        host.Panel.LineTool.Line.Should().Be(
            new ImageLine(new PointF(0, 30), new PointF(40, MathF.BitDecrement(100))));
    });


    [TestMethod]
    [DataRow(0, float.NaN)]
    [DataRow(1, float.NaN)]
    [DataRow(2, float.NaN)]
    [DataRow(3, float.NaN)]
    [DataRow(0, float.PositiveInfinity)]
    [DataRow(1, float.NegativeInfinity)]
    [DataRow(2, float.PositiveInfinity)]
    [DataRow(3, float.NegativeInfinity)]
    public Task Line_NotFinite_Throws(int coordinate, float value) => WithLine(host =>
    {
        float[] ends = [1, 2, 3, 4];
        ends[coordinate] = value;

        Action set = () => host.Panel.LineTool.Line =
            new ImageLine(new PointF(ends[0], ends[1]), new PointF(ends[2], ends[3]));

        set.Should().Throw<ArgumentException>();
        host.Panel.LineTool.Line.Should().Be(s_line);
    });


    [TestMethod]
    [DataRow(1.0, false)]
    [DataRow(1.5, false)]
    [DataRow(2.0, false)]
    [DataRow(1.0, true)]
    [DataRow(1.5, true)]
    [DataRow(2.0, true)]
    public Task Line_Horizontal_IsSharp(double scale, bool vertical) => OnPanel(scale, host =>
    {
        // Not black, so that the line's own black edge shows.
        SetImage(host.Panel, 100, 100, grey: 128);
        host.Panel.LineTool.Line = vertical
            ? new ImageLine(new PointF(50, 20), new PointF(50, 80))
            : new ImageLine(new PointF(20, 50), new PointF(80, 50));
        host.Settle();

        // Across the line, between the handles.
        int across = (int)(80 * scale);
        Color[] pixels = [.. Enumerable.Range(0, (int)(PanelSide * scale))
            .Select(i => vertical ? host.FramePixel(i, across) : host.FramePixel(across, i))];

        (int Start, int Length) run = LineRuns(pixels).Should().ContainSingle().Subject;
        run.Length.Should().Be((int)(2 * scale));
        pixels[run.Start - 1].Should().Be(s_black);
        pixels[run.Start + run.Length].Should().Be(s_black);
    });


    [TestMethod]
    public Task Line_IsDrawnWithHandles_OnlyInItsOwnMode() => WithLine(host =>
    {
        // Above the start, clear of the line, so that only a handle can colour it.
        host.FramePixel(20, 37).B.Should().BeGreaterThan(128);
        host.FramePixel(70, 90).Should().Be(s_lineColor);

        host.Panel.LineTool.IsLocked = true;
        host.Settle();
        host.FramePixel(20, 37).Should().Be(s_black);
        host.FramePixel(70, 90).Should().Be(s_lineColor);

        host.Panel.MouseMode = ImageMouseMode.Region;
        host.Settle();
        host.FramePixel(70, 90).Should().Be(s_black);
    });


    [TestMethod]
    public Task Drag_OffTheLine_DrawsANewOne() => WithLine(host =>
    {
        Log log = Listen(host);

        Drag(host, s_from, s_to);

        ShouldBeNear(host.Panel.LineTool.Line, s_drawn);
        log.Dragging.Should().HaveCount(2);
        log.Changed.Should().Equal(host.Panel.LineTool.Line);
    });


    [TestMethod]
    [DataRow(120.2, 40.3, 180.9, 101.6)]
    [DataRow(121.8, 41.9, 180.1, 100.2)]
    public Task Drag_OffTheLine_SnapsBothEndsToPixelCentres(double x, double y, double toX, double toY) => OnPanel(host =>
    {
        Drag(host, new Point(x, y), new Point(toX, toY));

        host.Panel.LineTool.Line.Should().Be(new ImageLine(new PointF(60.5f, 20.5f), new PointF(90.5f, 50.5f)));
    });


    [TestMethod]
    public Task Drag_WithinOnePixel_LeavesNoLine() => OnPanel(host =>
    {
        host.Panel.Zoom = 50;
        host.Settle();
        Point centre = host.Panel.MapImageToDisplay(new PointF(50.5f, 50.5f), DisplayPixelAlign.TopLeft);

        Drag(host, centre - new Vector(15, 0), centre + new Vector(15, 0));

        host.Panel.LineTool.Line.Should().BeNull();
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Drag_AnEndIntoTheOthersPixel_KeepsTheLastLine(bool isStart) => OnPanel(host =>
    {
        var left = new PointF(50.5f, 50.5f);
        var right = new PointF(53.5f, 50.5f);
        host.Panel.Zoom = 20;
        host.Panel.LineTool.Line = new ImageLine(left, right);
        host.Settle();
        Log log = Listen(host);
        Point OnPanelAt(float x) => host.Panel.MapImageToDisplay(new PointF(x, 50.5f), DisplayPixelAlign.TopLeft);

        host.Window.MouseDown(OnPanelAt(isStart ? 50.5f : 53.5f), MouseButton.Left);
        Move(host, OnPanelAt(isStart ? 52.5f : 51.5f));
        Move(host, OnPanelAt(isStart ? 53.2f : 50.8f));
        Release(host, OnPanelAt(isStart ? 53.2f : 50.8f));

        ImageLine expected = isStart
            ? new ImageLine(new PointF(52.5f, 50.5f), right)
            : new ImageLine(left, new PointF(51.5f, 50.5f));
        host.Panel.LineTool.Line.Should().Be(expected);
        log.Dragging.Should().Equal(expected);
        log.Changed.Should().Equal(expected);
    });


    [TestMethod]
    public Task Drag_ALineSetBetweenPixels_MovesItByWholePixels() => OnPanel(host =>
    {
        var line = new ImageLine(new PointF(10.25f, 20.75f), new PointF(60.125f, 20.75f));
        host.Panel.LineTool.Line = line;
        host.Panel.LineTool.Line.Should().Be(line);

        // By 10.3 and 5.4 pixels.
        Drag(host, new Point(70, 41.5), new Point(90.6, 52.3));

        host.Panel.LineTool.Line.Should().Be(new ImageLine(new PointF(20.25f, 25.75f), new PointF(70.125f, 25.75f)));
    });


    [TestMethod]
    [DataRow(17, 44, 27, 64, 15.5f, 30.5f, 60, 70, DisplayName = "The start")]
    [DataRow(123, 136, 133, 156, 10, 20, 65.5f, 80.5f, DisplayName = "The end")]
    public Task Drag_AnEnd_MovesOnlyThatEnd(
        double x, double y, double toX, double toY, float x1, float y1, float x2, float y2) => WithLine(host =>
    {
        // Pressed 5 units from the end, which must not jump to the pointer.
        Drag(host, new Point(x, y), new Point(toX, toY));

        ShouldBeNear(host.Panel.LineTool.Line, new ImageLine(new PointF(x1, y1), new PointF(x2, y2)));
    });


    [TestMethod]
    [DataRow(100, 50.5f, 70.5f, 54, 50)]
    [DataRow(108, 50, 50, 54.5f, 70.5f)]
    [DataRow(104, 50, 70, 54, 70)]
    public Task Drag_ShortLine_MovesTheNearerEndOrTheMiddle(
        double x, float startX, float startY, float endX, float endY) => OnPanel(host =>
    {
        // 8 units long on the panel, so both ends are within reach everywhere on it.
        host.Panel.LineTool.Line = new ImageLine(new PointF(50, 50), new PointF(54, 50));

        Drag(host, new Point(x, 100), new Point(x, 140));

        ShouldBeNear(host.Panel.LineTool.Line, new ImageLine(new PointF(startX, startY), new PointF(endX, endY)));
    });


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task Drag_WhollyBesideTheImage_KeepsTheOldLine(bool hasLine) => OnPanel(host =>
    {
        ImageLine? line = hasLine ? new ImageLine(new PointF(5, 20), new PointF(35, 70)) : null;
        SetImage(host.Panel, 40, 100);
        host.Panel.LineTool.Line = line;
        host.Settle();
        int events = 0;
        host.Panel.LineTool.LineDragging += (_, _) => events++;
        host.Panel.LineTool.LineChanged += (_, _) => events++;

        // The image covers 60 to 140 across.
        Drag(host, new Point(5, 50), new Point(30, 150));
        Drag(host, new Point(195, 50), new Point(170, 150));

        host.Panel.LineTool.Line.Should().Be(line);
        events.Should().Be(0);
    });


    [TestMethod]
    public Task Line_WithEqualEnds_IsDrawnAndCanBePulledApart() => OnPanel(host =>
    {
        var place = new PointF(50, 50);
        var dot = new ImageLine(place, place);
        host.Panel.LineTool.Line = dot;
        host.Settle();

        host.Panel.LineTool.Line.Should().Be(dot);
        host.FramePixel(100, 100).Should().Be(s_lineColor);
        host.FramePixel(110, 110).Should().Be(s_black);

        // The start is on top, so it goes first and uncovers the end.
        Drag(host, new Point(100, 100), new Point(140, 160));
        ShouldBeNear(host.Panel.LineTool.Line, new ImageLine(new PointF(70.5f, 80.5f), place));

        Drag(host, new Point(100, 100), new Point(60, 100));
        ShouldBeNear(host.Panel.LineTool.Line, new ImageLine(new PointF(70.5f, 80.5f), new PointF(30.5f, 50.5f)));
    });


    [TestMethod]
    public Task Drag_TheMiddle_MovesBothEnds() => WithLine(host =>
    {
        // 4 units beside the line, which must not jump to the pointer.
        Drag(host, new Point(73, 87), new Point(93, 77));

        ShouldBeNear(host.Panel.LineTool.Line, new ImageLine(new PointF(20, 15), new PointF(70, 65)));
    });


    [TestMethod]
    [DataRow(400, 90, 49, 20, 99, 70, DisplayName = "Right")]
    [DataRow(-100, -100, 0, 0, 50, 50, DisplayName = "Top left")]
    public Task Drag_TheMiddlePastTheEdge_KeepsLengthAndAngle(
        double toX, double toY, float x1, float y1, float x2, float y2) => WithLine(host =>
    {
        Drag(host, new Point(70, 90), new Point(toX, toY));

        ImageLine line = host.Panel.LineTool.Line!.Value;
        ShouldBeNear(line, new ImageLine(new PointF(x1, y1), new PointF(x2, y2)));
        line.End.X.Should().BeLessThan(100);
        (line.End.X - line.Start.X).Should().BeApproximately(50, 0.001f);
        (line.End.Y - line.Start.Y).Should().BeApproximately(50, 0.001f);
    });


    [TestMethod]
    public Task Drag_AnEndPastTheEdge_StaysInside() => WithLine(host =>
    {
        Drag(host, new Point(120, 140), new Point(400, 140));

        ImageLine line = host.Panel.LineTool.Line!.Value;
        line.End.Should().Be(new PointF(99.5f, 70.5f));
        line.Start.Should().Be(s_line.Start);
    });


    [TestMethod]
    public Task Click_OffTheLine_ClearsIt() => WithLine(host =>
    {
        Log log = Listen(host);

        Drag(host, s_from, s_from + new Vector(2, 0));

        host.Panel.LineTool.Line.Should().BeNull();
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().Equal((ImageLine?)null);
    });


    [TestMethod]
    public Task Click_OnTheLine_KeepsIt() => WithLine(host =>
    {
        Log log = Listen(host);

        Drag(host, new Point(70, 90), new Point(72, 90));

        host.Panel.LineTool.Line.Should().Be(s_line);
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Drag_BackToItsStart_LeavesNoLine(bool hadALine) => WithLine(host =>
    {
        if (!hadALine) { host.Panel.LineTool.Clear(); }
        Log log = Listen(host);

        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, s_to);
        Move(host, s_from);
        Release(host, s_from);

        host.Panel.LineTool.Line.Should().BeNull();
        log.Dragging.Should().HaveCount(2).And.HaveElementAt(1, null);
        log.Changed.Should().HaveCount(hadALine ? 1 : 0);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Drag_Interrupted_KeepsTheOldLine(bool byEscape) => WithLine(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, s_to);

        if (byEscape)
        {
            host.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
        }
        else
        {
            host.Panel.MouseMode = ImageMouseMode.None;
        }

        Move(host, new Point(190, 110));
        Release(host, new Point(190, 110));

        host.Panel.LineTool.Line.Should().Be(s_line);
        log.Changed.Should().BeEmpty();
        log.Dragging.Should().HaveCount(byEscape ? 2 : 1);
        if (byEscape) { log.Dragging[1].Should().Be(s_line); }
    });


    [TestMethod]
    [DataRow(Key.Left)]
    [DataRow(Key.Right)]
    [DataRow(Key.Up)]
    [DataRow(Key.Down)]
    public Task Arrows_AreNotHandled(Key key) => WithLine(host =>
    {
        host.Panel.Focus().Should().BeTrue();
        bool? handled = null;
        host.Window.AddHandler(InputElement.KeyDownEvent, (_, e) => handled = e.Handled, handledEventsToo: true);

        host.Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);

        handled.Should().BeFalse();
        host.Panel.LineTool.Line.Should().Be(s_line);
    });


    [TestMethod]
    [DataRow(20, 40, StandardCursorType.SizeAll, DisplayName = "The start")]
    [DataRow(120, 140, StandardCursorType.SizeAll, DisplayName = "The end")]
    [DataRow(70, 90, StandardCursorType.SizeAll, DisplayName = "The line")]
    [DataRow(70, 110, StandardCursorType.Cross, DisplayName = "Beside the line")]
    [DataRow(141, 21, StandardCursorType.Cross, DisplayName = "Far from it")]
    public Task Cursor_ShowsWhatAPressWouldDo(double x, double y, StandardCursorType expected) => WithLine(host =>
    {
        host.Window.MouseMove(new Point(x, y));

        host.Panel.Cursor?.ToString().Should().Be(expected.ToString());
    });


    // A very long line once it is zoomed in, which must stay quick to draw and in the right place.
    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Zoom200_LargeImage_IsDrawnQuickly(double scale) => HeadlessTestSession.RunAsync(() =>
    {
        const int width = 12_000;
        const int height = 9_000;
        using var host = new PanelHost(PanelSide, PanelSide, scale);
        SetImage(host.Panel, width, height, grey: 128);
        host.Panel.MouseMode = ImageMouseMode.Line;
        host.Panel.LineTool.Line = new ImageLine(new PointF(0, 0), new PointF(width - 4, height - 3));

        // Zooms in on a place on the line, a quarter of the way along, and pans that to the middle.
        var place = new PointF((width - 4) / 4f, (height - 3) / 4f);
        var middle = new Point(PanelSide / 2, PanelSide / 2);
        Point start = host.Panel.MapImageToDisplay(place, DisplayPixelAlign.TopLeft);
        host.Panel.ZoomAbout(start, 1e6).Should().BeTrue();
        host.Panel.Zoom.Should().Be(ZoomLimits.MaxZoom);
        Pan(host, start, middle);
        Point shown = host.Panel.MapImageToDisplay(place, DisplayPixelAlign.TopLeft);
        shown.X.Should().BeApproximately(middle.X, 1);

        var time = Stopwatch.StartNew();
        for (int i = 0; i < 3; i++)
        {
            host.Panel.InvalidateVisual();
            host.Settle();
            host.FramePixel(0, 0);
        }

        time.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));

        int row = (int)(shown.Y * scale);
        Color[] pixels = [.. Enumerable.Range(0, (int)(PanelSide * scale)).Select(x => host.FramePixel(x, row))];
        (int Start, int Length) run = LineRuns(pixels).Should().ContainSingle().Subject;
        (run.Start + (run.Length / 2.0)).Should().BeApproximately(shown.X * scale, 2);
        return Task.CompletedTask;
    });


    private static Task WithLine(Action<PanelHost> test) => OnPanel(host =>
    {
        host.Panel.LineTool.Line = s_line;
        host.Settle();
        test(host);
    });


    private static Task OnPanel(Action<PanelHost> test) => OnPanel(1, test);


    private static Task OnPanel(double scale, Action<PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, scale);
        SetImage(host.Panel, 100, 100);
        host.Panel.MouseMode = ImageMouseMode.Line;
        host.Settle();
        test(host);
        return Task.CompletedTask;
    });


    private static void SetImage(BitmapDisplayPanel panel, int width, int height, byte grey = 0)
    {
        byte[] pixels = new byte[width * height];
        Array.Fill(pixels, grey);
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    private static void ShouldBeNear(ImageLine? actual, ImageLine expected)
    {
        actual.Should().NotBeNull();
        ImageLine line = actual!.Value;
        line.Start.X.Should().BeApproximately(expected.Start.X, 0.01f);
        line.Start.Y.Should().BeApproximately(expected.Start.Y, 0.01f);
        line.End.X.Should().BeApproximately(expected.End.X, 0.01f);
        line.End.Y.Should().BeApproximately(expected.End.Y, 0.01f);
    }


    /// <summary>Presses, moves in two steps and releases.</summary>
    private static void Drag(PanelHost host, Point from, Point to)
    {
        host.Window.MouseDown(from, MouseButton.Left);
        Move(host, from + ((to - from) / 2));
        Move(host, to);
        Release(host, to);
    }


    /// <summary>Moves the pointer with the left button held.</summary>
    private static void Move(PanelHost host, Point position) =>
        host.Window.MouseMove(position, RawInputModifiers.LeftMouseButton);


    private static void Release(PanelHost host, Point position) => host.Window.MouseUp(position, MouseButton.Left);


    /// <summary>Drags with the spacebar held, which pans in every mode.</summary>
    private static void Pan(PanelHost host, Point from, Point to)
    {
        host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        host.Window.MouseDown(from, MouseButton.Left);
        Move(host, to);
        Release(host, to);
        host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
    }


    /// <summary>The unbroken runs of exactly the line's colour along a row or column of pixels.</summary>
    private static (int Start, int Length)[] LineRuns(Color[] pixels)
    {
        var runs = new List<(int Start, int Length)>();
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] != s_lineColor) { continue; }

            int start = i;
            while (i < pixels.Length && pixels[i] == s_lineColor) { i++; }
            runs.Add((start, i - start));
        }

        return [.. runs];
    }


    private static Log Listen(PanelHost host)
    {
        var log = new Log([], []);
        host.Panel.LineTool.LineDragging += (_, e) => log.Dragging.Add(e.Line);
        host.Panel.LineTool.LineChanged += (_, e) => log.Changed.Add(e.Line);
        return log;
    }


    /// <summary>The lines reported by the two events.</summary>
    private sealed record Log(List<ImageLine?> Dragging, List<ImageLine?> Changed);
}

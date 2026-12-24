using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Tests.Display;
using Color = System.Drawing.Color;
using DashStyle = CDS.ImageDisplay.Overlays.DashStyle;
using FontStyle = CDS.ImageDisplay.Overlays.FontStyle;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Tests.Overlays;

/// <summary>
/// Tests of <see cref="OverlayManager"/> on a panel: where shapes are drawn, batches, and changes from
/// worker threads and paint hooks.
/// </summary>
/// <remarks>
/// Unless a test says otherwise, a black 100 × 100 image fills a 200 × 200 panel, at two units per image pixel.
/// </remarks>
[TestClass]
[TestCategory("Overlays")]
public sealed class OverlayManagerTests
{
    private const int PanelSide = 200;

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);
    private static readonly RectangleF s_fullImage = new(0, 0, 100, 100);

    private static readonly Color s_black = Color.FromArgb(0, 0, 0);
    private static readonly Color s_red = Color.FromArgb(255, 0, 0);
    private static readonly Color s_blue = Color.FromArgb(0, 0, 255);


    [TestMethod]
    public Task BeginUpdate_PaintSeesPreviousFrameUntilOutermostScopeCloses() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);
        ShouldShow(host, s_red);
        Func<int> paints = CountPaints(host);

        IDisposable outer = overlays.BeginUpdate();
        IDisposable inner = overlays.BeginUpdate();
        overlays.ClearShapes();
        overlays.AddRectangle(s_fullImage, fillColor: Color.Blue);
        ShouldShow(host, s_red);

        inner.Dispose();
        ShouldShow(host, s_red);
        paints().Should().Be(0, "nothing repaints while an update is open");

        // A repaint for another reason must not show the unfinished set either.
        host.Panel.InvalidateVisual();
        ShouldShow(host, s_red);
        paints().Should().Be(1);

        outer.Dispose();
        ShouldShow(host, s_blue);
        paints().Should().Be(2);
    });


    [TestMethod]
    public Task BeginUpdate_ScopeDisposedTwice_EndsOnlyOnce() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);

        IDisposable outer = overlays.BeginUpdate();
        IDisposable inner = overlays.BeginUpdate();
        overlays.ClearShapes();

        inner.Dispose();
        inner.Dispose();
        host.Panel.InvalidateVisual();
        ShouldShow(host, s_red);

        outer.Dispose();
        ShouldShow(host, s_black);
    });


    [TestMethod]
    public Task Enabled_False_DrawsNothingAndKeepsShapes() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.Enabled.Should().BeTrue();
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);

        overlays.Enabled = false;
        ShouldShow(host, s_black);

        overlays.Enabled = true;
        ShouldShow(host, s_red);
    });


    [TestMethod]
    public Task Opacity_Half_ShowsTheImageThroughShapesAndText() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.Opacity.Should().Be(1);
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);
        overlays.TextPanel.BackgroundColor = s_blue;
        overlays.TextPanel.AddText("a");

        overlays.Opacity = 0.5;
        host.Settle();

        Color shape = host.FramePixel(100, 100);
        ((int)shape.R).Should().BeInRange(126, 129);
        host.FramePixel(12, 25).B.Should().BeInRange(126, 129);
    });


    [TestMethod]
    public Task Opacity_Zero_DrawsNothingAndKeepsShapes() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);

        overlays.Opacity = 0;
        ShouldShow(host, s_black);

        overlays.Opacity = 1;
        ShouldShow(host, s_red);
    });


    [TestMethod]
    [DataRow(-0.1)]
    [DataRow(1.1)]
    [DataRow(double.NaN)]
    public Task Opacity_OutOfRange_Throws(double opacity) => OnPanel(host =>
    {
        Action set = () => host.Panel.Overlays.Opacity = opacity;

        set.Should().Throw<ArgumentOutOfRangeException>();
        host.Panel.Overlays.Opacity.Should().Be(1);
    });



    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task Clear_RemovesShapes(bool shapesOnly) => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);
        overlays.TextPanel.BackgroundColor = s_blue;
        overlays.TextPanel.AddText("a");
        ShouldShow(host, s_red);
        host.FramePixel(12, 25).Should().Be(s_blue);

        if (shapesOnly) { overlays.ClearShapes(); } else { overlays.Clear(); }

        ShouldShow(host, s_black);
        host.FramePixel(12, 25).Should().Be(shapesOnly ? s_blue : s_black, "the text panel is not a shape");
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task AddRectangle_AtScale_HasSharpEdges(double scale) => OnPanel(scale, host =>
    {
        host.Panel.Overlays.AddRectangle(new RectangleF(10, 10, 50, 50), lineWidth: 2);
        host.Settle();

        // A row and a column through the middle each cross two edges.
        int middle = (int)(70 * scale);
        int side = (int)(PanelSide * scale);
        ShouldCrossTwoSharpEdges([.. Enumerable.Range(0, side).Select(x => host.FramePixel(x, middle))]);
        ShouldCrossTwoSharpEdges([.. Enumerable.Range(0, side).Select(y => host.FramePixel(middle, y))]);

        void ShouldCrossTwoSharpEdges(Color[] line)
        {
            line.Should().OnlyContain(c => c == s_red || c == s_black);
            string runs = string.Concat(line.Select(c => c == s_red ? '#' : ' '));
            runs.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(run => run.Length)
                .Should().Equal((int)(2 * scale), (int)(2 * scale));
        }
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Shapes_AfterZoomAndPan_StayOnTheImage(double scale) => OnPanel(scale, host =>
    {
        var rect = new RectangleF(40, 40, 20, 10);
        host.Panel.Overlays.AddRectangle(rect, fillColor: Color.Red);
        host.Settle();
        Rect before = host.Panel.MapImageToDisplay(rect, DisplayPixelAlign.TopLeft);
        ShouldCover(before);

        host.Panel.Zoom = 3.3 * scale;
        host.Window.MouseDown(new Point(100, 100), MouseButton.Left);
        host.Window.MouseMove(new Point(83, 125));
        host.Window.MouseUp(new Point(83, 125), MouseButton.Left);
        host.Settle();

        Rect after = host.Panel.MapImageToDisplay(rect, DisplayPixelAlign.TopLeft);
        after.Width.Should().BeApproximately(66, 0.01);
        ShouldCover(after);

        void ShouldCover(Rect mapped)
        {
            // The outline is one unit wide, and half of it is outside the rectangle.
            Rect expected = mapped.Inflate(0.5);
            PixelRect drawn = DrawnBounds(host, scale);
            ((double)drawn.X).Should().BeApproximately(expected.X * scale, 1);
            ((double)drawn.Y).Should().BeApproximately(expected.Y * scale, 1);
            ((double)drawn.Right).Should().BeApproximately(expected.Right * scale, 1);
            ((double)drawn.Bottom).Should().BeApproximately(expected.Bottom * scale, 1);
        }
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task AddCrosshair_AtAPositionFromMapDisplayToImage_IsUnderThePointer(double scale) => OnPanel(scale, host =>
    {
        var pointer = new Point(83, 117);
        host.Panel.Zoom = 20;

        host.Panel.Overlays.AddCrosshair(host.Panel.MapDisplayToImage(pointer));
        host.Settle();

        PixelRect drawn = DrawnBounds(host, scale);
        (drawn.X + (drawn.Width / 2.0)).Should().BeApproximately(pointer.X * scale, 1);
        (drawn.Y + (drawn.Height / 2.0)).Should().BeApproximately(pointer.Y * scale, 1);
    });


    [TestMethod]
    public Task MapImageToDisplayScaleFactor_AppliesToShapes() => OnPanel(host =>
    {
        host.Panel.Overlays.AddCircle(new PointF(100, 50), 10, fillColor: Color.Red);
        ShouldShow(host, s_black);

        host.Panel.MapImageToDisplayScaleFactor = 0.5f;
        host.Settle();

        // Image position (50, 25), with a radius of 5 image pixels.
        PixelRect drawn = DrawnBounds(host, 1);
        drawn.Center.Should().Be(new PixelPoint(100, 50));
        ((double)drawn.Width).Should().BeApproximately(20, 2);
    });


    [TestMethod]
    public Task AddShapes_ManyFromWorker_RepaintOnce() => OnPanel(host =>
    {
        Func<int> paints = CountPaints(host);

        OnWorker(() =>
        {
            for (int i = 0; i < 999; i++)
            {
                host.Panel.Overlays.AddCircle(new PointF(20, 20), 5);
            }

            host.Panel.Overlays.AddCircle(new PointF(50, 50), 5, fillColor: Color.Blue);
        });

        ShouldShow(host, s_blue);
        paints().Should().Be(1);

        // The panel must not think that a repaint is still waiting.
        OnWorker(host.Panel.Overlays.Clear);
        ShouldShow(host, s_black);
        paints().Should().Be(2);
    });


    [TestMethod]
    public Task AddShape_FromWorker_RepaintGivesWayToInput() => OnPanel(host =>
    {
        Func<int> paints = CountPaints(host);
        OnWorker(() => host.Panel.Overlays.AddRectangle(s_fullImage, fillColor: Color.Red));

        Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
        paints().Should().Be(0, "input runs before the repaint");

        ShouldShow(host, s_red);
        paints().Should().Be(1);
    });


    [TestMethod]
    public Task ReplaceShapes_FloodFromWorker_DoesNotStarveInput() => OnPanelAsync(1, async host =>
    {
        using var wheelSeen = new ManualResetEventSlim();
        using var flooding = new ManualResetEventSlim();
        int updates = 0;
        bool inputDispatched = false;
        bool floodEnded = false;

        // The panel handles the event itself, by zooming.
        host.Panel.AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => wheelSeen.Set(), handledEventsToo: true);

        // Lets a whole update go by during each repaint, so that another request is queued by the end of it.
        // That does not make the result independent of timing, because not every request leads to a repaint:
        // AddShape_FromWorker_RepaintGivesWayToInput checks the priority for certain. The wait stops once the
        // input job runs, because MouseWheel first waits for an empty queue.
        host.Panel.PaintOver += (_, _) =>
        {
            int target = Volatile.Read(ref updates) + 2;
            SpinWait.SpinUntil(
                () => inputDispatched || Volatile.Read(ref floodEnded) || Volatile.Read(ref updates) >= target,
                s_timeout);
        };

        // The worker stops itself at the deadline, so a starved dispatcher fails the test instead of
        // hanging it.
        Task<bool> flood = Task.Run(() =>
        {
            try
            {
                OverlayManager overlays = host.Panel.Overlays;
                var elapsed = Stopwatch.StartNew();

                while (!wheelSeen.IsSet && elapsed.Elapsed < s_timeout)
                {
                    using (overlays.BeginUpdate())
                    {
                        overlays.Clear();
                        overlays.AddCircle(new PointF(50, 50), 10, fillColor: Color.Red);
                    }

                    Interlocked.Increment(ref updates);
                    flooding.Set();
                }

                return wheelSeen.IsSet;
            }
            finally
            {
                Volatile.Write(ref floodEnded, true);
            }
        });

        bool started = flooding.Wait(s_timeout);

        // Input reaches a real window through the dispatcher at this priority.
        Dispatcher.UIThread.Post(
            () =>
            {
                inputDispatched = true;
                host.Window.MouseWheel(new Point(100, 100), new Vector(0, 1));
            },
            DispatcherPriority.Input);

        bool seenDuringFlood = await flood;
        host.Settle(); // If the input job was starved, it must still run before the window closes.

        started.Should().BeTrue();
        seenDuringFlood.Should().BeTrue("the wheel event must get through while overlays are changing");
        ShouldShow(host, s_red);
    });


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task AddShape_InsideAPaintHook_IsDrawnInTheNextFrame(bool under) => OnPanel(host =>
    {
        bool added = false;
        EventHandler<PanelPaintEventArgs> addOnce = (_, _) =>
        {
            if (added) { return; }
            added = true;
            host.Panel.Overlays.AddRectangle(s_fullImage, fillColor: Color.Red);
        };
        if (under) { host.Panel.PaintUnder += addOnce; } else { host.Panel.PaintOver += addOnce; }

        Repaint(host);

        added.Should().BeTrue();
        ShouldShow(host, s_red);
    });


    [TestMethod]
    public Task AddShape_InsideAnotherPanelsPaintHook_IsDrawnInTheNextFrame() => HeadlessTestSession.RunAsync(() =>
    {
        // Avalonia refuses to repaint any control in a window while it draws that window.
        var first = new BitmapDisplayPanel { Width = 100, HorizontalAlignment = HorizontalAlignment.Left };
        using var host = new PanelHost(first, 200, 100, 1);
        var second = new BitmapDisplayPanel { Width = 100, HorizontalAlignment = HorizontalAlignment.Right };
        host.Window.Content = null;
        host.Window.Content = new Panel { Children = { first, second } };
        SetBlackImage(second);
        host.Settle();
        host.FramePixel(150, 50).Should().Be(s_black);

        bool added = false;
        first.PaintOver += (_, _) =>
        {
            if (added) { return; }
            added = true;
            second.Overlays.AddRectangle(s_fullImage, fillColor: Color.Red);
        };
        first.InvalidateVisual();
        host.Settle();
        host.FramePixel(150, 50);
        host.Settle();

        added.Should().BeTrue();
        host.FramePixel(150, 50).Should().Be(s_red);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task AddShape_AfterAPaintHookThrew_RepaintsWithoutWaiting() => OnPanel(host =>
    {
        EventHandler<PanelPaintEventArgs> fail = (_, _) => throw new InvalidOperationException("From the hook.");
        host.Panel.PaintOver += fail;

        // Drawn on a bitmap, because an exception while a window is drawing would stop it for good.
        using (var bitmap = new RenderTargetBitmap(new PixelSize(PanelSide, PanelSide)))
        using (DrawingContext context = bitmap.CreateDrawingContext())
        {
            Action render = () => host.Panel.Render(context);
            render.Should().Throw<InvalidOperationException>().WithMessage("From the hook.");
        }

        host.Panel.PaintOver -= fail;
        Func<int> paints = CountPaints(host);
        host.Panel.Overlays.AddRectangle(s_fullImage, fillColor: Color.Red);

        // A panel that believed it was still rendering would have posted the repaint at a lower priority.
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
        paints().Should().Be(1);
    });


    [TestMethod]
    public Task NoImage_ShapesAreNotDrawn() => OnPanel(host =>
    {
        host.Panel.Overlays.AddCircle(PointF.Empty, 10, fillColor: Color.Red);

        // Its arms do not scale with the image, so in the corner it would show even though the mapping is empty.
        host.Panel.Overlays.AddCrosshair(new PointF(50, 50), length: 20, lineWidth: 3);
        host.Settle();
        host.FramePixel(0, 0).Should().Be(s_red);

        host.Panel.ClearImage();
        host.Settle();
        ((int)host.FramePixel(0, 0).R).Should().BeOneOf([0x30, 0x58], "only the hatch is drawn");
        foreach (int x in Enumerable.Range(0, 40))
        {
            foreach (int y in Enumerable.Range(0, 40))
            {
                Color pixel = host.FramePixel(x, y);
                pixel.R.Should().Be(pixel.G, $"nothing red is drawn at ({x}, {y})");
            }
        }

        SetBlackImage(host.Panel);
        host.Settle();
        host.FramePixel(0, 0).Should().Be(s_red);
    });


    [TestMethod]
    public Task Shapes_AreUnderPaintOver_AndClippedToThePanel() => HeadlessTestSession.RunAsync(() =>
    {
        var panel = new BitmapDisplayPanel { Width = 100, HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = false };
        using var host = new PanelHost(panel, 200, 100, 1);
        SetBlackImage(panel);
        panel.Overlays.AddRectangle(new RectangleF(-500, -500, 1000, 1000), fillColor: Color.Red);
        panel.PaintOver += (_, e) => e.Context.FillRectangle(Brushes.Blue, new Rect(0, 0, 50, 100));
        host.Settle();

        host.FramePixel(25, 50).Should().Be(s_blue);
        host.FramePixel(75, 50).Should().Be(s_red);
        host.FramePixel(150, 50).Should().NotBe(s_red);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task AddPolygon_ArrayChangedAfterwards_KeepsTheOriginalPoints() => OnPanel(host =>
    {
        PointF[] points = [new(0, 0), new(100, 0), new(100, 100), new(0, 100)];
        host.Panel.Overlays.AddPolygon(points, fillColor: Color.Red);
        Array.Clear(points);

        ShouldShow(host, s_red);
    });


    [TestMethod]
    public Task AddLine_ZeroWidth_IsOneUnitWide() => OnPanel(2, host =>
    {
        host.Panel.Overlays.AddLine(new PointF(0, 50), new PointF(100, 50), lineWidth: 0);
        host.Settle();

        Enumerable.Range(0, 400).Count(y => host.FramePixel(200, y) == s_red).Should().Be(2);
        Enumerable.Range(0, 400).Count(y => host.FramePixel(200, y) != s_black).Should().Be(2);
    });


    [TestMethod]
    public Task AddMethods_PassEveryArgumentToTheirShape() => HeadlessTestSession.RunAsync(() =>
    {
        var centre = new PointF(48, 52);
        var line = new LineStyle(Color.Lime, 3, DashStyle.Dash);
        var defaultLine = new LineStyle(Color.Red, 1, DashStyle.Solid);
        PointF[] corners = [new(10, 10), new(90, 20), new(30, 80)];

        ShouldDraw(
            o => o.AddRectangle(new RectangleF(10, 20, 60, 40), Color.Lime, 3, Color.Blue, DashStyle.Dash),
            new RectangleShape(new RectangleF(10, 20, 60, 40), line, Color.Blue));
        ShouldDraw(
            o => o.AddCircle(centre, 30, Color.Lime, 3, Color.Blue, DashStyle.Dash),
            new CircleShape(centre, 30, line, Color.Blue));
        ShouldDraw(
            o => o.AddEllipse(centre, 70, 30, 25, Color.Lime, 3, Color.Blue, DashStyle.Dash),
            new EllipseShape(centre, 70, 30, 25, line, Color.Blue));
        ShouldDraw(
            o => o.AddRotatedRectangle(centre, 60, 30, 25, Color.Lime, 3, Color.Blue, DashStyle.Dash),
            new RotatedRectangleShape(centre, 60, 30, 25, line, Color.Blue));
        ShouldDraw(
            o => o.AddDonut(centre, 35, 20, 8, 15, 200, 25, Color.Lime, 3, Color.Blue, DashStyle.Dash),
            new DonutShape(centre, 35, 20, 8, 15, 200, 25, line, Color.Blue));
        ShouldDraw(
            o => o.AddLine(new PointF(10, 20), new PointF(80, 60), Color.Lime, 3, DashStyle.Dash),
            new LineShape(new PointF(10, 20), new PointF(80, 60), line));
        ShouldDraw(
            o => o.AddPolygon(corners.Select(p => p), Color.Lime, 3, Color.Blue, DashStyle.Dash),
            new PolygonShape(corners, line, Color.Blue));
        ShouldDraw(
            o => o.AddCrosshair(centre, 20, 5, Color.Lime, 3, DashStyle.Dash),
            new CrosshairShape(centre, 20, 5, line));
        ShouldDraw(
            o => o.AddText("Hg", new PointF(10, 20), Color.Lime, 30, "Courier New", FontStyle.Underline),
            new TextShape("Hg", new PointF(10, 20), Color.Lime, 30, "Courier New", FontStyle.Underline));

        ShouldDraw(o => o.AddDonut(centre, 35, 20), new DonutShape(centre, 35, 20, 10, 0, 360, 0, defaultLine, null));
        ShouldDraw(o => o.AddCrosshair(centre), new CrosshairShape(centre, 10, 2, defaultLine));
        ShouldDraw(
            o => o.AddText("Hg", centre), new TextShape("Hg", centre, Color.Red, 12, "Arial", FontStyle.Regular));
        return Task.CompletedTask;

        static void ShouldDraw(Action<OverlayManager> add, OverlayShape expected)
        {
            var mapping = new OverlayMapping(default, 1, 1);
            var overlays = new OverlayManager(() => { });
            add(overlays);

            Color[,] actual = ShapeCanvas.Draw(mapping, context => overlays.DrawShapes(context, mapping));

            actual.Cast<Color>().Should().Contain(c => c != s_black);
            actual.Cast<Color>().SequenceEqual(ShapeCanvas.Draw(mapping, expected).Cast<Color>())
                .Should().BeTrue($"it should look like {expected}");
        }
    });


    [TestMethod]
    public void Add_InvalidArgument_ThrowsToTheCaller()
    {
        int repaints = 0;
        var overlays = new OverlayManager(() => repaints++);

        ShouldThrow<ArgumentNullException>("points", () => overlays.AddPolygon(null!));
        ShouldThrow<ArgumentNullException>("text", () => overlays.AddText(null!, PointF.Empty));
        ShouldThrow<ArgumentNullException>("fontName", () => overlays.AddText("a", PointF.Empty, fontName: null!));
        ShouldThrow<ArgumentException>("fontName", () => overlays.AddText("a", PointF.Empty, fontName: ""));

        foreach (float width in new[] { -1, -float.Epsilon, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Action[] adds =
            [
                () => overlays.AddRectangle(s_fullImage, lineWidth: width),
                () => overlays.AddCircle(PointF.Empty, 5, lineWidth: width),
                () => overlays.AddEllipse(PointF.Empty, 5, 5, lineWidth: width),
                () => overlays.AddRotatedRectangle(PointF.Empty, 5, 5, lineWidth: width),
                () => overlays.AddDonut(PointF.Empty, 5, 5, lineWidth: width),
                () => overlays.AddLine(PointF.Empty, PointF.Empty, lineWidth: width),
                () => overlays.AddPolygon([], lineWidth: width),
                () => overlays.AddCrosshair(PointF.Empty, lineWidth: width),
            ];
            foreach (Action add in adds) { ShouldThrow<ArgumentOutOfRangeException>("lineWidth", add); }
        }

        foreach (double size in new[] { -12, 0, 0.99, 10_000.1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            ShouldThrow<ArgumentOutOfRangeException>("fontSize", () => overlays.AddText("a", PointF.Empty, fontSize: size));
        }

        repaints.Should().Be(0);

        overlays.AddText("a", PointF.Empty, fontSize: 1);
        overlays.AddText("a", PointF.Empty, fontSize: 10_000);
        repaints.Should().Be(2);

        static void ShouldThrow<T>(string parameter, Action add)
            where T : ArgumentException => add.Should().ThrowExactly<T>().WithParameterName(parameter);
    }


    // An exception while drawing would stop the window from drawing at all.
    [TestMethod]
    public Task AddShapes_ExtremeValues_AreAcceptedAndDoNotStopThePanel() => OnPanel(host =>
    {
        OverlayManager overlays = host.Panel.Overlays;

        foreach (float value in new[] { float.NaN, float.PositiveInfinity, float.MaxValue, -float.MaxValue })
        {
            var point = new PointF(value, value);
            float width = value == float.MaxValue ? value : 1;
            overlays.AddRectangle(new RectangleF(value, value, value, value), lineWidth: width);
            overlays.AddCircle(point, value, lineWidth: width);
            overlays.AddEllipse(point, value, value, value, lineWidth: width);
            overlays.AddRotatedRectangle(point, value, value, value, lineWidth: width);
            overlays.AddDonut(point, value, value, value, value, value, value, lineWidth: width);
            overlays.AddLine(PointF.Empty, point, lineWidth: width);
            overlays.AddPolygon([PointF.Empty, new PointF(1, 1), point], lineWidth: width);
            overlays.AddCrosshair(point, value, value, lineWidth: width);
            overlays.AddText("a", point);
        }

        overlays.AddCircle(new PointF(-1000, -1000), 1, lineWidth: 1e30f, lineColor: Color.Transparent);
        overlays.AddText("a", PointF.Empty, fontSize: 10_000, color: Color.Transparent);
        overlays.AddRectangle(s_fullImage, fillColor: Color.Red);

        ShouldShow(host, s_red);
    });


    // Avalonia is very slow to measure dashed curves, which it does for a window but not for a bitmap. Only some
    // sizes are affected, and these each took about five seconds.
    [TestMethod]
    [DataRow(65f, 0f, 360f)]
    [DataRow(95f, 30f, 270f)]
    public Task AddDonut_DashedAtTheGreatestZoom_IsDrawnQuickly(float radius, float start, float sweep) => OnPanel(host =>
    {
        host.Panel.Zoom = ZoomLimits.MaxZoom;
        host.Settle();

        // The left of the outer edge passes through the middle of the panel.
        var centre = new PointF(50 + radius + 5, 50);
        host.Panel.Overlays.AddDonut(
            centre, radius, radius, thickness: 10, start, sweep, lineColor: Color.Red, fillColor: Color.Blue, lineStyle: DashStyle.Dash);

        ShouldBeDrawnQuickly(host);
        host.FramePixel(190, 100).Should().Be(s_blue, "it is inside the ring");
        host.FramePixel(10, 100).Should().Be(s_black, "it is outside the ring");
    });


    [TestMethod]
    [DataRow(360f)]
    [DataRow(270f)]
    public Task AddDonut_HugeRadius_IsDrawnQuickly(float sweep) => OnPanel(host =>
    {
        foreach (float radius in new[] { 1e6f, 1e12f, 1e30f })
        {
            host.Panel.Overlays.AddDonut(new PointF(50, 50), radius, radius, sweepAngle: sweep, lineStyle: DashStyle.Dash);
        }

        ShouldBeDrawnQuickly(host);
    });


    private static void ShouldBeDrawnQuickly(PanelHost host)
    {
        var time = Stopwatch.StartNew();
        host.Settle();
        host.FramePixel(0, 0);
        time.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
    }


    private static Task OnPanel(Action<PanelHost> test) => OnPanel(1, test);


    private static Task OnPanel(double scale, Action<PanelHost> test) => OnPanelAsync(scale, host =>
    {
        test(host);
        return Task.CompletedTask;
    });


    private static Task OnPanelAsync(double scale, Func<PanelHost, Task> test) => HeadlessTestSession.RunAsync(async () =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, scale);
        SetBlackImage(host.Panel);
        ShouldShow(host, s_black);
        await test(host);
    });


    /// <summary>
    /// Runs an action on another thread and waits without running dispatcher jobs, so anything it posts is
    /// still waiting afterwards.
    /// </summary>
    private static void OnWorker(Action action) =>
        Task.Run(action).Wait(s_timeout).Should().BeTrue("a worker must not wait for the UI thread");


    private static void SetBlackImage(BitmapDisplayPanel panel)
    {
        using var source = new BufferImageSource(new byte[100 * 100], 0, 100, 100, 100, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    /// <summary>Counts the repaints from now on.</summary>
    private static Func<int> CountPaints(PanelHost host)
    {
        int count = 0;
        host.Panel.PaintOver += (_, _) => count++;
        return () => count;
    }


    /// <summary>Repaints the panel for certain, and leaves anything the paint hooks posted waiting.</summary>
    private static void Repaint(PanelHost host)
    {
        host.Panel.InvalidateVisual();
        host.Settle();
        host.FramePixel(0, 0);
    }


    /// <summary>Checks the middle of the panel after running everything that is waiting.</summary>
    private static void ShouldShow(PanelHost host, Color expected)
    {
        host.Settle();
        host.FramePixel((int)(host.Window.RenderScaling * PanelSide / 2), (int)(host.Window.RenderScaling * PanelSide / 2))
            .Should().Be(expected);
    }


    /// <summary>The smallest rectangle, in physical pixels, around everything drawn in red.</summary>
    private static PixelRect DrawnBounds(PanelHost host, double scale)
    {
        int side = (int)(PanelSide * scale);
        (int X, int Y)[] drawn =
        [
            .. from y in Enumerable.Range(0, side)
               from x in Enumerable.Range(0, side)
               where host.FramePixel(x, y).R > 64
               select (x, y),
        ];
        drawn.Should().NotBeEmpty();

        return new PixelRect(
            new PixelPoint(drawn.Min(p => p.X), drawn.Min(p => p.Y)),
            new PixelPoint(drawn.Max(p => p.X) + 1, drawn.Max(p => p.Y) + 1));
    }
}

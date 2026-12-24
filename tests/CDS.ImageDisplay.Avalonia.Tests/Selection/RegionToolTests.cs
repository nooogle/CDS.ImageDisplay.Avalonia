using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Selection;
using CDS.ImageDisplay.Tests.Display;
using Bitmap = Avalonia.Media.Imaging.Bitmap;
using Color = System.Drawing.Color;
using DashStyle = CDS.ImageDisplay.Overlays.DashStyle;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using Rectangle = System.Drawing.Rectangle;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Tests.Selection;

/// <summary>
/// Tests of <see cref="RegionTool"/> with the region set from code: what is kept, and what is drawn.
/// </summary>
/// <remarks>
/// Unless a test says otherwise, a black 100 × 100 image fills a 200 × 200 panel, at two units per image
/// pixel, and the mode is <see cref="ImageMouseMode.Region"/>.
/// </remarks>
[TestClass]
[TestCategory("Selection")]
public sealed class RegionToolTests
{
    private const int PanelSide = 200;

    private static readonly Rectangle s_region = new(20, 20, 60, 60);

    // Where the edges and handles of s_region are on the panel.
    private const int Near = 40;
    private const int Middle = 100;
    private const int Far = 160;

    private static readonly Color s_black = Color.FromArgb(0, 0, 0);
    private static readonly Color s_grey = Color.FromArgb(128, 128, 128);
    private static readonly Color s_red = Color.FromArgb(255, 0, 0);
    private static readonly Color s_lime = Color.FromArgb(0, 255, 0);
    private static readonly Color s_lineColor = Color.FromArgb(Color.DeepSkyBlue.ToArgb());


    [TestMethod]
    public Task Settings_HaveTheirDefaults() => OnPanel(host =>
    {
        RegionTool tool = host.Panel.RegionTool;

        tool.Region.Should().BeNull();
        tool.IsLocked.Should().BeFalse();
        tool.IsVisible.Should().BeTrue();
        tool.LineColor.Should().Be(Color.DeepSkyBlue);
        tool.GrabDistance.Should().Be(10);
    });


    [TestMethod]
    [DataRow(-0.1)]
    [DataRow(100.1)]
    [DataRow(double.NaN)]
    public Task GrabDistance_OutOfRange_Throws(double distance) => OnPanel(host =>
    {
        Action set = () => host.Panel.RegionTool.GrabDistance = distance;

        set.Should().Throw<ArgumentException>();
        host.Panel.RegionTool.GrabDistance.Should().Be(10);
    });


    [TestMethod]
    public Task Region_SetBeforeAnyImage_SurvivesUntilTheImageArrives() => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, 1);
        host.Panel.MouseMode = ImageMouseMode.Region;
        host.Panel.RegionTool.Region = new Rectangle(10, 20, 30, 40);

        SetImage(host.Panel, 100, 80);
        host.Settle();

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(10, 20, 30, 40));
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task Region_SetBeforeAnyImage_IsClippedWhenTheImageArrives() => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, 1);
        host.Panel.RegionTool.Region = new Rectangle(10, 20, 500, 500);
        host.Panel.RegionTool.Region.Should().Be(new Rectangle(10, 20, 500, 500));

        SetImage(host.Panel, 100, 80);

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(10, 20, 90, 60));
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task Region_SetWhileInAnotherMode_AppearsWhenThatModeIsSelected() => OnPanel(host =>
    {
        host.Panel.MouseMode = ImageMouseMode.None;
        host.Panel.RegionTool.Region = s_region;
        host.Settle();
        CountLinePixels(host).Should().Be(0);

        host.Panel.MouseMode = ImageMouseMode.Region;
        host.Settle();

        host.Panel.RegionTool.Region.Should().Be(s_region);
        CountLinePixels(host).Should().BePositive();
    });


    [TestMethod]
    public Task Region_SurvivesSwitchingModeAwayAndBack() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = new Rectangle(1, 2, 30, 40);

        host.Panel.MouseMode = ImageMouseMode.Line;
        host.Panel.MouseMode = ImageMouseMode.Region;

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(1, 2, 30, 40));
    });


    [TestMethod]
    public Task Region_IsClampedToTheImage() => OnPanel(host =>
    {
        SetImage(host.Panel, 100, 80);

        host.Panel.RegionTool.Region = new Rectangle(90, 70, 500, 500);
        host.Panel.RegionTool.Region.Should().Be(new Rectangle(90, 70, 10, 10));

        host.Panel.RegionTool.Region = new Rectangle(-10, -20, 30, 50);
        host.Panel.RegionTool.Region.Should().Be(new Rectangle(0, 0, 20, 30));
    });


    [TestMethod]
    public Task Region_Clear_LeavesNoRegion() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;
        host.Settle();
        CountLinePixels(host).Should().BePositive();

        host.Panel.RegionTool.Clear();
        host.Settle();

        host.Panel.RegionTool.Region.Should().BeNull();
        CountLinePixels(host).Should().Be(0);
    });


    [TestMethod]
    public Task Region_SetFromCode_DoesNotRaiseRegionChanged() => OnPanel(host =>
    {
        int raised = 0;
        host.Panel.RegionTool.RegionChanged += (_, _) => raised++;
        host.Panel.RegionTool.RegionDragging += (_, _) => raised++;

        host.Panel.RegionTool.Region = new Rectangle(3, 4, 20, 25);
        host.Panel.RegionTool.Clear();

        raised.Should().Be(0);
    });


    [TestMethod]
    public Task Region_SurvivesClearImage() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;

        host.Panel.ClearImage();
        host.Settle();
        host.Panel.RegionTool.Region.Should().Be(s_region);

        SetImage(host.Panel, 100, 100);
        host.Settle();
        host.Panel.RegionTool.Region.Should().Be(s_region);
    });


    [TestMethod]
    public Task Region_LargerThanInt_IsClippedNotLost() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = new Rectangle(10, 10, int.MaxValue, int.MaxValue);

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(10, 10, 90, 90));
    });


    [TestMethod]
    [DataRow(0, 0, 0, 0)]
    [DataRow(10, 10, -5, 5)]
    [DataRow(200, 0, 10, 10)]
    public Task Region_EmptyNegativeOrOutside_IsNone(int x, int y, int width, int height) => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;

        host.Panel.RegionTool.Region = new Rectangle(x, y, width, height);

        host.Panel.RegionTool.Region.Should().BeNull();
    });


    [TestMethod]
    public Task Region_ScaleFactor_UsesTheMappedImageSize() => OnPanel(host =>
    {
        host.Panel.MapImageToDisplayScaleFactor = 0.5f;
        host.Panel.RegionTool.Region = new Rectangle(0, 0, 500, 500);
        host.Panel.RegionTool.Region.Should().Be(new Rectangle(0, 0, 200, 200));

        host.Panel.MapImageToDisplayScaleFactor = 1;
        host.Panel.RegionTool.Region.Should().Be(new Rectangle(0, 0, 100, 100));
    });


    [TestMethod]
    public Task Region_SmallerImage_IsClippedBeforeImageSizeChanged() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = new Rectangle(10, 20, 60, 60);
        var seen = new List<Rectangle?>();
        int changed = 0;
        host.Panel.ImageSizeChanged += (_, _) => seen.Add(host.Panel.RegionTool.Region);
        host.Panel.RegionTool.RegionChanged += (_, _) => changed++;

        SetImage(host.Panel, 50, 40);

        seen.Should().Equal(new Rectangle(10, 20, 40, 20));
        changed.Should().Be(0);
    });


    [TestMethod]
    public Task Region_SmallerImage_IsClippedBeforeTheZoomChanges() => OnPanel(host =>
    {
        BitmapDisplayPanel panel = host.Panel;
        panel.RegionTool.Region = new Rectangle(10, 20, 60, 60);
        panel.LineTool.Line = new ImageLine(new PointF(10, 10), new PointF(90, 10));
        var seen = new List<(System.Drawing.Size Image, Rectangle? Region, bool IsLineInside)>();
        panel.PropertyChanged += (_, e) =>
        {
            if (e.Property == BitmapDisplayPanel.ZoomProperty)
            {
                seen.Add((panel.ImageSize, panel.RegionTool.Region, panel.LineTool.Line!.Value.End.X < 50));
            }
        };

        SetImage(panel, 50, 40);

        seen.Should().Equal((new System.Drawing.Size(50, 40), new Rectangle(10, 20, 40, 20), true));
    });


    [TestMethod]
    public Task Region_ClippingItSetsAnotherImage_EveryToolHasTheLastSize() => OnPanel(host =>
    {
        BitmapDisplayPanel panel = host.Panel;
        panel.RegionTool.Region = new Rectangle(10, 10, 85, 85);
        panel.RegionTool.PropertyChanged += (_, e) =>
        {
            if (e.Property == RegionTool.RegionProperty && panel.ImageSize.Width == 80) { SetImage(panel, 40, 40); }
        };

        SetImage(panel, 80, 80);

        var size = new System.Drawing.Size(40, 40);
        panel.ImageSize.Should().Be(size);
        panel.RegionTool.ImageSize.Should().Be(size);
        panel.LineTool.ImageSize.Should().Be(size);
        panel.PointsTool.ImageSize.Should().Be(size);

        panel.LineTool.Line = new ImageLine(new PointF(5, 5), new PointF(70, 70));
        float last = MathF.BitDecrement(40);
        panel.LineTool.Line.Should().Be(new ImageLine(new PointF(5, 5), new PointF(last, last)));
    });


    [TestMethod]
    public Task ScaleFactor_NaN_IsIgnored() => OnPanel(host =>
    {
        host.Panel.MapImageToDisplayScaleFactor = 0.5f;
        host.Panel.RegionTool.Region = s_region;
        var line = new ImageLine(new PointF(10, 20), new PointF(150, 160));
        host.Panel.LineTool.Line = line;

        host.Panel.MapImageToDisplayScaleFactor = float.NaN;

        host.Panel.MapImageToDisplayScaleFactor.Should().Be(0.5f);
        host.Panel.RegionTool.Region.Should().Be(s_region);
        host.Panel.LineTool.Line.Should().Be(line);
    });


    [TestMethod]
    public Task Region_BoundTwoWay_ReturnsTheClippedValue() => OnPanel(host =>
    {
        var model = new ViewModel();
        host.Panel.RegionTool.Bind(RegionTool.RegionProperty, new Binding(nameof(model.Region)) { Source = model });

        model.Region = new Rectangle(0, 0, 500, 50);

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(0, 0, 100, 50));
        model.Region.Should().Be(new Rectangle(0, 0, 100, 50));
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Region_AtScale_HasSharpEdges(double scale) => OnPanel(scale, host =>
    {
        // Not black, so that the line's own black edge shows.
        SetImage(host.Panel, 100, 100, grey: 128);
        host.Panel.RegionTool.Region = s_region;
        host.Settle();

        // A row and a column between the handles each cross two edges.
        int between = (int)(70 * scale);
        int side = (int)(PanelSide * scale);
        ShouldCrossTwoSharpEdges([.. Enumerable.Range(0, side).Select(x => host.FramePixel(x, between))]);
        ShouldCrossTwoSharpEdges([.. Enumerable.Range(0, side).Select(y => host.FramePixel(between, y))]);

        void ShouldCrossTwoSharpEdges(Color[] line)
        {
            (int Start, int Length)[] runs = LineRuns(line);
            runs.Select(run => run.Length).Should().Equal((int)(2 * scale), (int)(2 * scale));

            foreach ((int start, int length) in runs)
            {
                line[start - 1].Should().Be(s_black);
                line[start + length].Should().Be(s_black);

                // At a scale of 1.5 the black edge is one and a half pixels wide.
                int before = line[start - 2].R;
                ((int)line[start + length + 1].R).Should().BeCloseTo(before, 2, "the edge is equally wide on both sides");
            }

            line[0].Should().Be(s_grey);
            line[between].Should().Be(s_grey, "the region is not filled");
        }
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Region_AfterZoomAndPan_StaysOnTheImage(double scale) => OnPanel(scale, host =>
    {
        var region = new Rectangle(40, 40, 20, 10);
        host.Panel.RegionTool.Region = region;
        host.Panel.Zoom = 3.3 * scale;
        Pan(host, new Point(100, 100), new Point(83, 125));
        host.Settle();

        Rect mapped = host.Panel.MapImageToDisplay((RectangleF)region, DisplayPixelAlign.TopLeft);
        mapped.Width.Should().BeApproximately(66, 0.01);
        mapped.Center.X.Should().BeApproximately(83, 0.5, "the view was panned");

        // A quarter of the way along each side is clear of the handles.
        int row = (int)((mapped.Y + (mapped.Height / 4)) * scale);
        int column = (int)((mapped.X + (mapped.Width / 4)) * scale);
        int side = (int)(PanelSide * scale);
        ShouldHaveEdgesAt([.. Enumerable.Range(0, side).Select(x => host.FramePixel(x, row))], mapped.Left, mapped.Right);
        ShouldHaveEdgesAt([.. Enumerable.Range(0, side).Select(y => host.FramePixel(column, y))], mapped.Top, mapped.Bottom);

        void ShouldHaveEdgesAt(Color[] line, double first, double second)
        {
            double[] centres = [.. LineRuns(line).Select(run => run.Start + (run.Length / 2.0))];
            centres.Should().HaveCount(2);
            centres[0].Should().BeApproximately(first * scale, 1);
            centres[1].Should().BeApproximately(second * scale, 1);
        }
    });


    [TestMethod]
    public Task Locked_HasNoHandles() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;
        host.Settle();

        // Beside the line, so that only a handle can colour them: a position outwards from each one.
        (int X, int Y)[] handles =
        [
            (Near - 3, Near - 1), (Middle, Near - 3), (Far + 2, Near - 1),
            (Near - 3, Middle), (Far + 2, Middle),
            (Near - 3, Far), (Middle, Far + 2), (Far + 2, Far),
        ];
        handles.Should().OnlyContain(p => host.FramePixel(p.X, p.Y).B > 128);

        host.Panel.RegionTool.IsLocked = true;
        host.Settle();

        handles.Should().OnlyContain(p => host.FramePixel(p.X, p.Y) == s_black);
        host.FramePixel(Middle, Near).Should().Be(s_lineColor, "the line stays");
    });


    [TestMethod]
    [DataRow(15, false)]
    [DataRow(16, true)]
    public Task Handles_InTheMiddle_NeedASideOf32Units(int width, bool expected) => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = new Rectangle(20, 20, width, 60);
        host.Settle();

        (host.FramePixel(Near + width, Near - 3).B > 128).Should().Be(expected);
        host.FramePixel(Near - 3, Middle).B.Should().BeGreaterThan(128, "the other side is long enough");
        host.FramePixel(Near - 3, Near - 1).B.Should().BeGreaterThan(128, "corners always have one");
    });


    [TestMethod]
    public Task LineColor_Changed_RecoloursTheRegion() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;
        host.Settle();
        host.FramePixel(Near, 70).Should().Be(s_lineColor);

        host.Panel.RegionTool.LineColor = Color.Lime;
        host.Settle();

        host.FramePixel(Near, 70).Should().Be(s_lime);
        host.FramePixel(Middle, Near - 2).Should().Be(s_lime, "handles have the same colour");
    });


    [TestMethod]
    public Task Hidden_OtherModesAndNoImage_DrawNothing() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;
        ShouldBeDrawn(true, "nothing hides it");

        host.Panel.RegionTool.IsVisible = false;
        ShouldBeDrawn(false, "it is hidden");
        host.Panel.RegionTool.IsVisible = true;
        ShouldBeDrawn(true, "it is shown again");

        foreach (ImageMouseMode mode in Enum.GetValues<ImageMouseMode>().Where(mode => mode != ImageMouseMode.Region))
        {
            host.Panel.MouseMode = mode;
            ShouldBeDrawn(false, $"the mode is {mode}");
        }

        host.Panel.MouseMode = ImageMouseMode.Region;
        ShouldBeDrawn(true, "its mode is back");

        host.Panel.ClearImage();
        ShouldBeDrawn(false, "there is no image");

        void ShouldBeDrawn(bool expected, string because)
        {
            host.Settle();
            (CountLinePixels(host) > 0).Should().Be(expected, because);
        }
    });


    [TestMethod]
    public Task DrawOrder_IsOverlaysThenSelectionThenPaintOver() => OnPanel(host =>
    {
        host.Panel.Overlays.AddRectangle(new RectangleF(0, 0, 100, 100), fillColor: Color.Red);
        host.Panel.RegionTool.Region = s_region;
        host.Settle();
        host.FramePixel(70, 70).Should().Be(s_red);
        host.FramePixel(Near, 70).Should().Be(s_lineColor);

        host.Panel.PaintOver += (_, e) => e.Context.FillRectangle(Brushes.Lime, new Rect(0, 0, PanelSide, PanelSide));
        host.Panel.InvalidateVisual();
        host.Settle();

        host.FramePixel(Near, 70).Should().Be(s_lime);
        CountLinePixels(host).Should().Be(0);
    });


    [TestMethod]
    public Task OverlayOpacityAndEnabled_DoNotAffectTheRegion() => OnPanel(host =>
    {
        host.Panel.Overlays.AddRectangle(new RectangleF(0, 0, 100, 100), fillColor: Color.Red);
        host.Panel.RegionTool.Region = s_region;

        host.Panel.Overlays.Opacity = 0;
        host.Settle();
        host.FramePixel(70, 70).Should().Be(s_black);
        host.FramePixel(Near, 70).Should().Be(s_lineColor);

        host.Panel.Overlays.Opacity = 1;
        host.Panel.Overlays.Enabled = false;
        host.Settle();
        host.FramePixel(70, 70).Should().Be(s_black);
        host.FramePixel(Near, 70).Should().Be(s_lineColor);
    });


    [TestMethod]
    public Task RenderImageWithOverlays_LeavesOutTheRegion() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;
        host.Settle();
        CountLinePixels(host).Should().BePositive();

        using Bitmap? image = host.Panel.RenderImageWithOverlays();

        // Shown in a second panel, at one screen pixel to an image pixel, to read its pixels.
        using var copy = new PanelHost(100, 100, 1);
        copy.Panel.SetImage(image);
        copy.Settle();
        (from y in Enumerable.Range(0, 100) from x in Enumerable.Range(0, 100) select copy.FramePixel(x, y))
            .Should().OnlyContain(pixel => pixel == s_black);
    });


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task Set_InsideAPaintHook_IsDrawnInTheNextFrame(bool under) => OnPanel(host =>
    {
        bool isSet = false;
        EventHandler<PanelPaintEventArgs> setOnce = (_, _) =>
        {
            if (isSet) { return; }
            isSet = true;
            host.Panel.RegionTool.Region = s_region;
            host.Panel.RegionTool.LineColor = Color.Lime;
        };
        if (under) { host.Panel.PaintUnder += setOnce; } else { host.Panel.PaintOver += setOnce; }

        // Paints once, and leaves what the hook posted waiting.
        host.Panel.InvalidateVisual();
        host.Settle();
        host.FramePixel(0, 0);

        isSet.Should().BeTrue();
        host.Settle();
        host.FramePixel(Near, 70).Should().Be(s_lime);
    });


    // Dashes and curves that grow with the zoom once took Avalonia seconds to draw.
    [TestMethod]
    [DataRow(1.0, false)]
    [DataRow(1.5, false)]
    [DataRow(2.0, false)]
    [DataRow(1.0, true)]
    [DataRow(1.5, true)]
    [DataRow(2.0, true)]
    public Task Zoom200_LargeImage_IsDrawnQuickly(double scale, bool rightEdge) => HeadlessTestSession.RunAsync(() =>
    {
        const int width = 12_000;
        const int height = 9_000;
        using var host = new PanelHost(PanelSide, PanelSide, scale);
        SetImage(host.Panel, width, height, grey: 128);
        host.Panel.Overlays.AddRectangle(new RectangleF(1, 1, width - 2, height - 2), lineStyle: DashStyle.Dash);
        host.Panel.Overlays.AddCircle(new PointF(width / 2, height / 2), height / 2, lineStyle: DashStyle.Dash);
        host.Panel.MouseMode = ImageMouseMode.Region;
        host.Panel.RegionTool.Region = new Rectangle(1, 1, width - 2, height - 2);

        // Zooms in on a place on the left or right edge, a quarter of the way down, and pans that to the middle.
        // The right edge is where coordinates are largest.
        var edge = new PointF(rightEdge ? width - 1 : 1, height / 4);
        var middle = new Point(PanelSide / 2, PanelSide / 2);
        Point start = host.Panel.MapImageToDisplay(edge, DisplayPixelAlign.TopLeft);
        host.Panel.ZoomAbout(start, 1e6).Should().BeTrue();
        host.Panel.Zoom.Should().Be(ZoomLimits.MaxZoom);
        Pan(host, start, middle);
        Point shown = host.Panel.MapImageToDisplay(edge, DisplayPixelAlign.TopLeft);
        shown.X.Should().BeApproximately(middle.X, 1);

        var time = Stopwatch.StartNew();
        for (int i = 0; i < 3; i++)
        {
            host.Panel.InvalidateVisual();
            host.Settle();
            host.FramePixel(0, 0);
        }

        time.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));

        int row = (int)(middle.Y * scale);
        Color[] line = [.. Enumerable.Range(0, (int)(PanelSide * scale)).Select(x => host.FramePixel(x, row))];
        (int Start, int Length) run = LineRuns(line).Should().ContainSingle().Subject;
        (run.Start + (run.Length / 2.0)).Should().BeApproximately(shown.X * scale, 1);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task FromWorker_Throws() => OnPanel(host =>
    {
        RegionTool tool = host.Panel.RegionTool;

        ShouldThrow(() => _ = tool.Region);
        ShouldThrow(() => tool.Region = s_region);
        ShouldThrow(() => _ = tool.IsLocked);
        ShouldThrow(() => tool.IsLocked = true);

        tool.Region.Should().BeNull();
        tool.IsLocked.Should().BeFalse();

        // A thread of its own: waiting for a task can run it here, on the UI thread.
        static void ShouldThrow(Action action)
        {
            Exception? thrown = null;
            var worker = new Thread(() =>
            {
                try { action(); }
                catch (Exception exception) { thrown = exception; }
            });
            worker.Start();
            worker.Join(TimeSpan.FromSeconds(10)).Should().BeTrue();
            thrown.Should().BeOfType<InvalidOperationException>();
        }
    });


    private static Task OnPanel(Action<PanelHost> test) => OnPanel(1, test);


    private static Task OnPanel(double scale, Action<PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, scale);
        SetImage(host.Panel, 100, 100);
        host.Panel.MouseMode = ImageMouseMode.Region;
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


    /// <summary>Drags with the spacebar held, which pans in every mode.</summary>
    private static void Pan(PanelHost host, Point from, Point to)
    {
        host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        host.Window.MouseDown(from, MouseButton.Left);
        host.Window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        host.Window.MouseUp(to, MouseButton.Left);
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


    /// <summary>Counts the pixels in the whole frame that have exactly the line's colour.</summary>
    private static int CountLinePixels(PanelHost host)
    {
        int side = (int)(PanelSide * host.Window.RenderScaling);
        return (from y in Enumerable.Range(0, side)
                from x in Enumerable.Range(0, side)
                where host.FramePixel(x, y) == s_lineColor
                select x).Count();
    }


    private sealed class ViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public Rectangle? Region
        {
            get;
            set { field = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Region))); }
        }
    }
}

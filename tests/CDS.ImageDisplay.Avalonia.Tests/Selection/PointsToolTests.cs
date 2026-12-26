using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Overlays;
using CDS.ImageDisplay.Selection;
using CDS.ImageDisplay.Tests.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using Rectangle = System.Drawing.Rectangle;

namespace CDS.ImageDisplay.Tests.Selection;

/// <summary>
/// Tests of <see cref="PointsTool"/>: what is kept, what is drawn, and adding, moving and removing points by hand.
/// </summary>
/// <remarks>
/// Unless a test says otherwise, a black 100 × 100 image fills a 200 × 200 panel, at two units per image pixel,
/// and the mode is <see cref="ImageMouseMode.Points"/>.
/// </remarks>
[TestClass]
[TestCategory("Selection")]
public sealed class PointsToolTests
{
    private const int PanelSide = 200;

    // Two points at the centres of pixels, and where they are on the panel.
    private static readonly PointF s_first = new(20.5f, 30.5f);
    private static readonly PointF s_second = new(70.5f, 10.5f);
    private static readonly Point s_atFirst = new(41, 61);
    private static readonly Point s_atSecond = new(141, 21);

    // On the image and off both points.
    private static readonly PointF s_free = new(50.5f, 60.5f);
    private static readonly Point s_atFree = new(101, 121);

    private static readonly PointF s_setByHandler = new(5, 6);

    private static readonly Color s_black = Color.FromArgb(0, 0, 0);
    private static readonly Color s_lineColor = Color.FromArgb(Color.DeepSkyBlue.ToArgb());


    [TestMethod]
    public Task Click_AddsAPointMeasuredFromPixelCorners() => OnPanel(host =>
    {
        Log log = Listen(host);

        Click(host, s_atFirst);
        Click(host, s_atSecond);

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        log.Changed.Select(change => change.Index).Should().Equal(0, 1);
        log.Changed[0].Points.Should().Equal(s_first);
        log.Changed[1].Points.Should().Equal(s_first, s_second);
    });


    [TestMethod]
    [DataRow(199)]
    [DataRow(199.5)]
    public Task Click_InTheOuterHalfOfAnEdgePixel_IsKeptThere(double x) => OnPanel(host =>
    {
        Click(host, new Point(x, 101));

        host.Panel.PointsTool.Points.Should().Equal(new PointF(99.5f, 50.5f));
    });


    [TestMethod]
    public Task Click_WithAScaleFactor_ReachesTheWholeImage() => OnPanel(host =>
    {
        // As for a 200 × 200 image shown at half its size.
        host.Panel.MapImageToDisplayScaleFactor = 0.5f;

        Click(host, new Point(181, 181));

        host.Panel.PointsTool.Points.Should().Equal(new PointF(181.5f, 181.5f));
    });


    [TestMethod]
    public Task Press_ShowsTheNewPointAtOnce() => WithPoints(host =>
    {
        Log log = Listen(host);

        host.Window.MouseDown(s_atFree, MouseButton.Left);
        host.Settle();

        ShouldBeDrawn(host, s_atFree);
        log.Dragging.Should().ContainSingle().Which.Index.Should().Be(2);
        log.Dragging[0].Points.Should().Equal(s_first, s_second, s_free);
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        log.Changed.Should().BeEmpty();

        Release(host, s_atFree);
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second, s_free);
        log.Dragging.Should().ContainSingle("the point has not moved since");
        log.Changed.Should().ContainSingle();
    });


    [TestMethod]
    public Task Drag_FromAFreePlace_AddsThePointWhereItEnds() => WithPoints(host =>
    {
        Log log = Listen(host);

        // Less than a drag of an existing point needs.
        Drag(host, s_atFree, s_atFree + new Vector(2, 0));

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second, new PointF(51.5f, 60.5f));

        // The press, then the next pixel. The last move stays in that pixel.
        log.Dragging.Should().HaveCount(2);
        log.Changed.Should().ContainSingle();
    });


    [TestMethod]
    public Task Escape_WhileAddingAPoint_RemovesIt() => WithPoints(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_atFree, MouseButton.Left);

        PressKey(host, Key.Escape);
        host.Settle();

        host.FramePixel((int)s_atFree.X, (int)s_atFree.Y).Should().Be(s_black);
        log.Dragging.Should().HaveCount(2);
        log.Dragging[1].Points.Should().Equal(s_first, s_second);
        log.Dragging[1].Index.Should().Be(2);

        Move(host, new Point(150, 150));
        Release(host, new Point(150, 150));
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        log.Dragging.Should().HaveCount(2);
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Drag_MovesThePointUnderThePointerAndReportsOnce() => WithPoints(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_atFirst, MouseButton.Left);
        Move(host, new Point(81, 81));
        Move(host, s_atFree);
        host.Settle();

        log.Changed.Should().BeEmpty("nothing has changed until the drag ends");
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        ShouldBeDrawn(host, s_atFree);
        host.FramePixel((int)s_atFirst.X, (int)s_atFirst.Y).Should().Be(s_black, "only the new place is drawn");

        Release(host, s_atFree);
        host.Panel.PointsTool.Points.Should().Equal(s_free, s_second);
        log.Dragging.Should().HaveCount(2).And.OnlyContain(change => change.Index == 0);
        log.Changed.Should().ContainSingle().Which.Index.Should().Be(0);
        log.Changed[0].Points.Should().Equal(s_free, s_second);
    });


    [TestMethod]
    public Task Drag_GrabbedBesideItsCentre_DoesNotJump() => WithPoints(host =>
    {
        Drag(host, s_atFirst + new Vector(6, -4), s_atFree + new Vector(6, -4));

        host.Panel.PointsTool.Points[0].X.Should().BeApproximately(s_free.X, 0.001f);
        host.Panel.PointsTool.Points[0].Y.Should().BeApproximately(s_free.Y, 0.001f);
    });


    [TestMethod]
    public Task Drag_PastTheEdge_KeepsThePointOnTheImage() => WithPoints(host =>
    {
        SetImage(host.Panel, 100, 80);
        host.Settle();

        Point grabbed = host.Panel.MapImageToDisplay(s_first, DisplayPixelAlign.TopLeft);
        Drag(host, grabbed, new Point(-100, 1000));

        host.Panel.PointsTool.Points.Should().Equal(new PointF(0.5f, 79.5f), s_second);
    });


    [TestMethod]
    public Task Drag_BackToItsStart_ChangesNothing() => WithPoints(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_atFirst, MouseButton.Left);
        Move(host, s_atFree);
        Move(host, s_atFree);
        log.Dragging.Should().ContainSingle("the second move was to the same place");

        Move(host, s_atFirst);
        Release(host, s_atFirst);

        log.Dragging.Should().HaveCount(2);
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Drag_WhoseReleaseWasLost_EndsAtTheNextMove() => WithPoints(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_atFirst, MouseButton.Left);
        Move(host, s_atFree);

        // The button was released over another window, so this panel was not told.
        host.Window.MouseMove(new Point(140, 140));
        host.Window.MouseMove(new Point(160, 20));

        host.Panel.PointsTool.Points.Should().Equal(s_free, s_second);
        log.Changed.Should().ContainSingle();
        host.Panel.MouseMode = ImageMouseMode.None;
        ShouldPan(host);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Drag_PointsSetFromCode_TheNewOnesWin(bool sameAsBefore) => WithPoints(host =>
    {
        PointF[] set = sameAsBefore ? [s_first, s_second] : [s_setByHandler];
        Log log = Listen(host);
        host.Window.MouseDown(s_atSecond, MouseButton.Left);

        host.Panel.PointsTool.Points = set;
        Move(host, s_atFree);
        Release(host, s_atFree);

        host.Panel.PointsTool.Points.Should().Equal(set);
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    [DataRow("Escape", false)]
    [DataRow("Capture lost", false)]
    [DataRow("Capture lost", true)]
    [DataRow("ClearImage", true)]
    [DataRow("Another image size", false)]
    [DataRow("Another image size", true)]
    [DataRow("Mode", true)]
    [DataRow("Locked", true)]
    [DataRow("Hidden", false)]
    [DataRow("Hidden", true)]
    public Task Drag_Interrupted_KeepsTheOldPoints(string interruption, bool adding) => WithPoints(host =>
    {
        IPointer? pointer = null;
        host.Panel.ImagePointerPressed += (_, e) => pointer = e.PointerEvent.Pointer;
        Log log = Listen(host);
        host.Window.MouseDown(adding ? s_atFree : s_atFirst, MouseButton.Left);
        Move(host, new Point(120, 160));
        int reports = log.Dragging.Count;

        switch (interruption)
        {
            case "Escape": PressKey(host, Key.Escape); break;
            case "Capture lost": pointer!.Capture(null); break;
            case "ClearImage": host.Panel.ClearImage(); break;
            case "Another image size": SetImage(host.Panel, 90, 90); break;
            case "Mode": host.Panel.MouseMode = ImageMouseMode.Custom; break;
            case "Locked": host.Panel.PointsTool.IsLocked = true; break;
            default: host.Panel.PointsTool.IsVisible = false; break;
        }

        Move(host, new Point(130, 130));
        Release(host, new Point(130, 130));

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        log.Changed.Should().BeEmpty();
        log.Dragging.Should().HaveCount(interruption is "Escape" or "Capture lost" ? reports + 1 : reports);
        log.Dragging[^1].Index.Should().Be(adding ? 2 : 0);
    });


    [TestMethod]
    public Task Drag_WhileFramesOfTheSameSizeArrive_CarriesOn() => WithPoints(host =>
    {
        host.Window.MouseDown(s_atFirst, MouseButton.Left);
        Move(host, new Point(81, 81));
        SetImage(host.Panel, 100, 100);
        host.Settle();
        Move(host, s_atFree);
        Release(host, s_atFree);

        host.Panel.PointsTool.Points.Should().Equal(s_free, s_second);
    });


    [TestMethod]
    public Task ClickOnAPoint_ChangesNothing() => WithPoints(host =>
    {
        Log log = Listen(host);

        Drag(host, s_atFirst + new Vector(1, 1), s_atFirst + new Vector(3, 1));

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task RightClick_RemovesOnlyThePointUnderThePointer() => WithPoints(host =>
    {
        Log log = Listen(host);

        Click(host, s_atFree, MouseButton.Right);
        log.Changed.Should().BeEmpty("there is no point there");
        Click(host, s_atFirst, MouseButton.Right);

        host.Panel.PointsTool.Points.Should().Equal(s_second);
        log.Changed.Should().ContainSingle().Which.Index.Should().Be(0);
        log.Changed[0].Points.Should().Equal(s_second);
        log.Dragging.Should().BeEmpty();
    });


    [TestMethod]
    public Task RightClick_OnAPoint_OpensNoMenu() => WithPoints(host =>
    {
        Func<int> opened = AddMenu(host);

        Click(host, s_atFirst, MouseButton.Right);

        host.Panel.PointsTool.Points.Should().Equal(s_second);
        opened().Should().Be(0);
    });


    [TestMethod]
    public Task RightClick_Elsewhere_OpensTheMenu() => WithPoints(host =>
    {
        Func<int> opened = AddMenu(host);

        Click(host, s_atFree, MouseButton.Right);
        opened().Should().Be(1);

        // The point removed now must not affect the click after it.
        Click(host, s_atFirst, MouseButton.Right);
        Click(host, s_atFirst, MouseButton.Right);
        opened().Should().Be(2);
    });


    [TestMethod]
    [DataRow(ImageMouseMode.Points)]
    [DataRow(ImageMouseMode.None)]
    public Task RightClick_WhoseReleaseWasLost_DoesNotStopTheNextMenu(ImageMouseMode nextMode) => WithPoints(host =>
    {
        Func<int> opened = AddMenu(host);
        host.Window.MouseDown(s_atFirst, MouseButton.Right);
        host.Window.MouseMove(s_atFree);
        host.Panel.MouseMode = nextMode;

        Click(host, s_atFree, MouseButton.Right);

        host.Panel.PointsTool.Points.Should().Equal(s_second);
        opened().Should().Be(1);
    });


    [TestMethod]
    public Task RightClick_DuringALeftDrag_RemovesNothing() => WithPoints(host =>
    {
        Func<int> opened = AddMenu(host);
        Log log = Listen(host);
        host.Window.MouseDown(s_atFree, MouseButton.Left);

        RightClickWithLeftHeld(host, s_atSecond);
        Move(host, s_atFree);
        Release(host, s_atFree);

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second, s_free);
        log.Changed.Should().ContainSingle();
        opened().Should().Be(0);
        Click(host, new Point(150, 150), MouseButton.Right);
        opened().Should().Be(1);
    });


    // The left button is still down, but its drag is over, so the right one works.
    [TestMethod]
    public Task RightClick_AfterEscapeWithLeftStillHeld_DoesNotStopTheNextMenu() => WithPoints(host =>
    {
        Func<int> opened = AddMenu(host);
        host.Window.MouseDown(s_atFree, MouseButton.Left);
        PressKey(host, Key.Escape);

        RightClickWithLeftHeld(host, s_atSecond);
        Release(host, s_atSecond);

        host.Panel.PointsTool.Points.Should().Equal(s_first);
        opened().Should().Be(0);
        Click(host, s_atFree, MouseButton.Right);
        opened().Should().Be(1);
    });


    // A left drag that ends, in any way, releases the capture while the right button is still down.
    [TestMethod]
    [DataRow("Left first")]
    [DataRow("Right first")]
    [DataRow("Escape")]
    [DataRow("Mode")]
    public Task RightClick_OnAPointWithALeftDragMeanwhile_OpensNoMenu(string ending) => WithPoints(host =>
    {
        Func<int> opened = AddMenu(host);
        host.Window.MouseDown(s_atFirst, MouseButton.Right);
        host.Window.MouseDown(s_atFree, MouseButton.Left, RawInputModifiers.RightMouseButton);

        if (ending == "Escape") { PressKey(host, Key.Escape); }
        if (ending == "Mode") { host.Panel.MouseMode = ImageMouseMode.None; }

        if (ending == "Right first")
        {
            host.Window.MouseUp(s_atFree, MouseButton.Right, RawInputModifiers.LeftMouseButton);
            host.Window.MouseUp(s_atFree, MouseButton.Left);
        }
        else
        {
            host.Window.MouseUp(s_atFree, MouseButton.Left, RawInputModifiers.RightMouseButton);
            host.Window.MouseUp(s_atFree, MouseButton.Right);
        }

        host.Panel.PointsTool.Points.Should().Equal(ending is "Escape" or "Mode" ? [s_second] : [s_second, s_free]);
        opened().Should().Be(0);

        Click(host, new Point(150, 150), MouseButton.Right);
        opened().Should().Be(1);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task RightClick_PanelRemovedAndAddedBack_DoesNotStopTheNextMenu(bool byHandler) => WithPoints(host =>
    {
        var parent = (Decorator)host.Window.Content!;
        Func<int> opened = AddMenu(host);
        if (byHandler) { host.Panel.PointsTool.PointsChanged += (_, _) => parent.Child = null; }

        host.Window.MouseDown(s_atFirst, MouseButton.Right);
        parent.Child = null;
        host.Settle();
        host.Window.MouseUp(s_atFirst, MouseButton.Right);
        parent.Child = host.Panel;

        // In this mode nothing but a fresh press can clear what the last one left behind.
        host.Panel.MouseMode = ImageMouseMode.None;
        host.Settle();
        opened().Should().Be(0);

        Click(host, s_atFree, MouseButton.Right);
        opened().Should().Be(1);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task RightClick_LockedOrHidden_RemovesNothing(bool locked) => WithPoints(host =>
    {
        if (locked) { host.Panel.PointsTool.IsLocked = true; }
        else { host.Panel.PointsTool.IsVisible = false; }
        Func<int> opened = AddMenu(host);

        Click(host, s_atFirst, MouseButton.Right);

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        opened().Should().Be(1);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task LockedOrHidden_LeftDragPans(bool locked) => WithPoints(host =>
    {
        if (locked) { host.Panel.PointsTool.IsLocked = true; }
        else { host.Panel.PointsTool.IsVisible = false; }

        ShouldPan(host);

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
    });


    [TestMethod]
    public Task ClickOutsideTheImage_AddsNothing() => OnPanel(host =>
    {
        // Leaves a strip of 50 units above and below the image.
        SetImage(host.Panel, 100, 50);
        host.Settle();
        Log log = Listen(host);

        Click(host, new Point(100, 48));
        Click(host, new Point(100, 152));

        host.Panel.PointsTool.Points.Should().BeEmpty();
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Press_BesideTheImage_Pans() => OnPanel(host =>
    {
        SetImage(host.Panel, 100, 50);

        // Within reach of the press, which is still beside the image.
        host.Panel.PointsTool.Points = [new PointF(50, 0)];
        host.Settle();
        Rect before = host.Panel.PaintRect;

        Drag(host, new Point(100, 45), new Point(120, 35));

        host.Panel.PaintRect.X.Should().BeApproximately(before.X + 20, 0.001);
        host.Panel.PaintRect.Y.Should().BeApproximately(before.Y - 10, 0.001);
        host.Panel.PointsTool.Points.Should().Equal(new PointF(50, 0));
    });


    [TestMethod]
    [DataRow(ImageMouseMode.None)]
    [DataRow(ImageMouseMode.Region)]
    [DataRow(ImageMouseMode.Line)]
    [DataRow(ImageMouseMode.Custom)]
    public Task OtherModes_KeepThePointsButDoNotEditThem(ImageMouseMode mode) => WithPoints(host =>
    {
        host.Panel.MouseMode = mode;
        Log log = Listen(host);

        Click(host, s_atFree);
        Drag(host, s_atSecond, s_atFree);
        Click(host, s_atFirst, MouseButton.Right);

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Drag_DoesNotPanTheImageAndGivesTheButtonBack() => OnPanel(host =>
    {
        Rect view = host.Panel.PaintRect;
        Drag(host, s_atFirst, s_atFree);
        host.Panel.PaintRect.Should().Be(view);

        // Changing the mode ends the drag.
        host.Window.MouseDown(s_atSecond, MouseButton.Left);
        host.Panel.MouseMode = ImageMouseMode.None;
        Move(host, new Point(150, 150));
        Release(host, new Point(150, 150));
        host.Panel.PaintRect.Should().Be(view);

        ShouldPan(host);
        host.Panel.PointsTool.Points.Should().Equal(s_free);
    });


    [TestMethod]
    public Task Clear_RemovesEveryPointSilently() => WithPoints(host =>
    {
        Log log = Listen(host);

        host.Panel.PointsTool.Clear();
        host.Settle();

        host.Panel.PointsTool.Points.Should().BeEmpty();
        host.FramePixel((int)s_atFirst.X, (int)s_atFirst.Y).Should().Be(s_black);
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    [DataRow(100, 50.5f, 70.5f, 52, 50)]
    [DataRow(104, 50, 50, 52.5f, 70.5f)]
    public Task Drag_WithTwoPointsInReach_MovesTheNearest(
        double x, float firstX, float firstY, float secondX, float secondY) => OnPanel(host =>
    {
        host.Panel.PointsTool.Points = [new PointF(50, 50), new PointF(52, 50), new PointF(90, 90)];

        Drag(host, new Point(x, 100), new Point(x, 140));

        host.Panel.PointsTool.Points.Should().Equal(
            new PointF(firstX, firstY), new PointF(secondX, secondY), new PointF(90, 90));
    });


    [TestMethod]
    public Task RightClick_WithTwoPointsInReach_RemovesTheNearest() => OnPanel(host =>
    {
        host.Panel.PointsTool.Points = [new PointF(50, 50), new PointF(52, 50)];

        host.Window.MouseDown(new Point(100, 100), MouseButton.Right);
        host.Window.MouseUp(new Point(100, 100), MouseButton.Right);

        host.Panel.PointsTool.Points.Should().Equal(new PointF(52, 50));
    });


    [TestMethod]
    [DataRow(40.1, 60.1)]
    [DataRow(41.9, 61.9)]
    public Task Click_AnywhereInAPixel_AddsAPointAtItsCentre(double x, double y) => OnPanel(host =>
    {
        Click(host, new Point(x, y));

        host.Panel.PointsTool.Points.Should().Equal(s_first);
    });


    [TestMethod]
    public Task Drag_APointSetBetweenPixels_SnapsItToAPixelCentre() => OnPanel(host =>
    {
        var point = new PointF(50.2f, 50.9f);
        host.Panel.PointsTool.Points = [point];
        host.Panel.PointsTool.Points.Should().Equal(point);

        Drag(host, new Point(100.4, 101.8), new Point(120.4, 101.8));

        host.Panel.PointsTool.Points.Should().Equal(new PointF(60.5f, 50.5f));
    });


    [TestMethod]
    public Task Points_InTheSamePlace_TheLastIsGrabbed() => OnPanel(host =>
    {
        host.Panel.PointsTool.Points = [new PointF(50, 50), new PointF(50, 50), new PointF(90, 90)];

        Drag(host, new Point(100, 100), new Point(100, 140));

        host.Panel.PointsTool.Points.Should().Equal(new PointF(50, 50), new PointF(50.5f, 70.5f), new PointF(90, 90));
    });


    [TestMethod]
    [DataRow(9.5, true)]
    [DataRow(10.5, false)]
    public Task GrabDistance_IsARadius(double distance, bool isGrabbed) => WithPoints(host =>
    {
        // Diagonally, where a square would reach further.
        double along = distance / Math.Sqrt(2);

        Click(host, s_atFirst + new Vector(along, along));

        host.Panel.PointsTool.Points.Should().HaveCount(isGrabbed ? 2 : 3);
    });


    [TestMethod]
    public Task Points_ArrayChangedAfterwards_KeepsTheOriginal() => OnPanel(host =>
    {
        PointF[] points = [s_first, s_second];
        host.Panel.PointsTool.Points = points;

        points[0] = s_free;

        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
        host.Panel.PointsTool.Points.Should().NotBeAssignableTo<PointF[]>("the caller could change that");
    });


    [TestMethod]
    public Task Points_Null_Throws() => WithPoints(host =>
    {
        Action set = () => host.Panel.PointsTool.Points = null!;

        set.Should().Throw<ArgumentNullException>();
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
    });


    [TestMethod]
    [DataRow(float.NaN, 1)]
    [DataRow(1, float.NaN)]
    [DataRow(float.PositiveInfinity, 1)]
    [DataRow(1, float.NegativeInfinity)]
    public Task Points_NotFinite_Throws(float x, float y) => WithPoints(host =>
    {
        Action set = () => host.Panel.PointsTool.Points = [s_free, new PointF(x, y)];

        set.Should().Throw<ArgumentException>();
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);
    });


    [TestMethod]
    public Task Points_SetToAnEqualList_IsNotAChange() => WithPoints(host =>
    {
        IReadOnlyList<PointF> before = host.Panel.PointsTool.Points;
        int changes = 0;
        host.Panel.PointsTool.PropertyChanged += (_, _) => changes++;

        host.Panel.PointsTool.Points = [s_first, s_second];
        changes.Should().Be(0);
        host.Panel.PointsTool.Points.Should().BeSameAs(before);

        host.Panel.PointsTool.Points = [s_second, s_first];
        changes.Should().Be(1);
    });


    [TestMethod]
    public Task Points_BoundTwoWay_FollowEachOther() => OnPanel(host =>
    {
        var model = new ViewModel { Points = [s_first] };
        using (host.Panel.PointsTool.Bind(PointsTool.PointsProperty, new Binding(nameof(model.Points)) { Source = model }))
        {
            host.Panel.PointsTool.Points.Should().Equal(s_first);

            Click(host, s_atSecond);
            model.Points.Should().Equal(s_first, s_second);

            model.Points = [s_free];
            host.Panel.PointsTool.Points.Should().Equal(s_free);
        }
    });


    [TestMethod]
    public Task Points_OutsideASmallerImage_AreKeptButNotDrawn() => OnPanel(host =>
    {
        var outside = new PointF(60, 25);
        host.Panel.PointsTool.Points = [new PointF(10, 10), outside];
        Log log = Listen(host);

        // At four units per pixel, x = 60 would be off the panel, so it is panned into view.
        SetImage(host.Panel, 50, 50);
        host.Settle();
        host.Panel.MouseMode = ImageMouseMode.None;
        Drag(host, new Point(150, 100), new Point(50, 100));
        host.Panel.MouseMode = ImageMouseMode.Points;
        host.Settle();
        Point position = host.Panel.MapImageToDisplay(outside, DisplayPixelAlign.TopLeft);
        position.X.Should().BeInRange(20, 180);
        Color background = host.FramePixel((int)position.X, 5);

        host.Panel.PointsTool.Points.Should().Equal(new PointF(10, 10), outside);
        host.FramePixel((int)position.X, (int)position.Y).Should().Be(background);
        log.Changed.Should().BeEmpty();

        SetImage(host.Panel, 100, 100);
        host.Settle();
        ShouldBeDrawn(host, host.Panel.MapImageToDisplay(outside, DisplayPixelAlign.TopLeft));
    });


    [TestMethod]
    public Task Points_SurviveClearImage() => WithPoints(host =>
    {
        host.Panel.ClearImage();
        host.Settle();
        host.Panel.PointsTool.Points.Should().Equal(s_first, s_second);

        SetImage(host.Panel, 100, 100);
        host.Settle();
        ShouldBeDrawn(host, s_atFirst);
    });


    [TestMethod]
    public Task Numbers_AreThePlaceInTheList() => OnPanel(host =>
    {
        var second = new PointF(50, 50);
        Color[] Frame(params PointF[] points)
        {
            host.Panel.PointsTool.Points = points;
            host.Settle();
            return [.. from y in Enumerable.Range(90, 45) from x in Enumerable.Range(90, 45) select host.FramePixel(x, y)];
        }

        Color[] bothInside = Frame(new PointF(10, 10), second);
        Color[] firstOutside = Frame(new PointF(150, 10), second);
        Color[] alone = Frame(second);

        firstOutside.Should().Equal(bothInside);
        alone.Should().NotEqual(bothInside, "it is number 1 there");
    });


    [TestMethod]
    [DataRow(ImageMouseMode.None)]
    [DataRow(ImageMouseMode.Region)]
    [DataRow(ImageMouseMode.Line)]
    [DataRow(ImageMouseMode.Points)]
    [DataRow(ImageMouseMode.Custom)]
    public Task Points_AreDrawnInEveryMode(ImageMouseMode mode) => WithPoints(host =>
    {
        host.Panel.MouseMode = mode;
        host.Settle();
        ShouldBeDrawn(host, s_atFirst);
        ShouldBeDrawn(host, s_atSecond);

        host.Panel.PointsTool.IsVisible = false;
        host.Settle();
        host.FramePixel((int)s_atFirst.X, (int)s_atFirst.Y).Should().Be(s_black);
    });


    [TestMethod]
    public Task Points_AreDrawnUnderTheActiveTool() => OnPanel(host =>
    {
        host.Panel.MouseMode = ImageMouseMode.Region;
        host.Panel.RegionTool.LineColor = Color.Red;
        host.Panel.RegionTool.Region = new Rectangle(20, 20, 60, 60);

        // On the region's left edge, between its handles.
        host.Panel.PointsTool.Points = [new PointF(20, 35)];
        host.Settle();

        host.FramePixel(40, 70).Should().Be(Color.FromArgb(Color.Red.ToArgb()));
    });


    [TestMethod]
    public Task LineColor_Changed_RecoloursMarkersAndNumbers() => WithPoints(host =>
    {
        BlueNear().Should().BeGreaterThan(0);

        host.Panel.PointsTool.LineColor = Color.Red;
        host.Settle();

        host.FramePixel((int)s_atFirst.X, (int)s_atFirst.Y).Should().Be(Color.FromArgb(Color.Red.ToArgb()));
        BlueNear().Should().Be(0);

        // Pixels with any blue around the first point and its number.
        int BlueNear() => (from y in Enumerable.Range(45, 50) from x in Enumerable.Range(25, 50) select host.FramePixel(x, y))
            .Count(color => color.B > 0);
    });


    [TestMethod]
    [DataRow(1.0, false)]
    [DataRow(1.5, false)]
    [DataRow(2.0, false)]
    [DataRow(1.0, true)]
    [DataRow(1.5, true)]
    [DataRow(2.0, true)]
    public Task Marker_IsCentredOnThePoint(double scale, bool zoomedIn) => OnPanel(scale, host =>
    {
        var point = new PointF(40.3f, 60.7f);
        host.Panel.PointsTool.Points = [point];

        if (zoomedIn)
        {
            Point before = host.Panel.MapImageToDisplay(point, DisplayPixelAlign.TopLeft);
            host.Panel.ZoomAbout(before, 1e6).Should().BeTrue();
            host.Panel.Zoom.Should().Be(ZoomLimits.MaxZoom);
        }

        host.Settle();
        Point centre = host.Panel.MapImageToDisplay(point, DisplayPixelAlign.TopLeft) * scale;

        // Across and down through the middle of the circle, which misses the number.
        int reach = (int)(12 * scale);
        ShouldBeCentred(centre.X, x => host.FramePixel(x, (int)centre.Y));
        ShouldBeCentred(centre.Y, y => host.FramePixel((int)centre.X, y));

        void ShouldBeCentred(double expected, Func<int, Color> pixelAt)
        {
            int[] coloured = [.. Enumerable.Range((int)expected - reach, 2 * reach).Where(i => pixelAt(i).B > 128)];
            double width = coloured[^1] + 1 - coloured[0];
            width.Should().BeApproximately(14 * scale, 1.5, "the circle has a radius of 6 and a line 2 wide");
            (coloured[0] + (width / 2)).Should().BeApproximately(expected, 1);
        }
    });


    // The dashed circle passes through the view, and is very large at this zoom. Few of the points are in view.
    [TestMethod]
    public Task ManyPoints_PaintQuickly() => HeadlessTestSession.RunAsync(() =>
    {
        const int side = 1000;
        const int count = 2000;
        using var host = new PanelHost(PanelSide, PanelSide, 1);
        SetImage(host.Panel, side, side);
        host.Panel.MouseMode = ImageMouseMode.Points;
        host.Panel.Overlays.AddCircle(new PointF(200, 500), 300, lineStyle: DashStyle.Dash);

        // Spread evenly, with the last one in the middle of the view.
        var middle = new PointF(500, 500);
        host.Panel.PointsTool.Points =
            [.. Enumerable.Range(0, count - 1).Select(i => new PointF((i % 50 * 20) + 5, (i / 50 * 25) + 5)), middle];
        Point start = host.Panel.MapImageToDisplay(middle, DisplayPixelAlign.TopLeft);
        host.Panel.ZoomAbout(start, 1e6).Should().BeTrue();
        host.Panel.Zoom.Should().Be(ZoomLimits.MaxZoom);

        var time = Stopwatch.StartNew();
        for (int i = 0; i < 3; i++)
        {
            host.Panel.InvalidateVisual();
            host.Settle();
            host.FramePixel(0, 0);
        }

        time.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(2));
        ShouldBeDrawn(host, host.Panel.MapImageToDisplay(middle, DisplayPixelAlign.TopLeft));
        return Task.CompletedTask;
    });


    // Its circle is off the panel, but its number, at the lower right, is not.
    [TestMethod]
    public Task Marker_WhollyOutsideExceptItsNumber_IsStillDrawn() => OnPanel(host =>
    {
        SetImage(host.Panel, 100, 100);
        host.Panel.PointsTool.Points = [new PointF(5, 50)];
        host.Panel.MouseMode = ImageMouseMode.None;
        Drag(host, new Point(100, 100), new Point(81, 100));
        host.Panel.MapImageToDisplay(new PointF(5, 50), DisplayPixelAlign.TopLeft).X.Should().BeApproximately(-9, 0.001);
        host.Panel.PointsTool.Points = [.. Enumerable.Repeat(new PointF(5, 50), 100)];
        host.Settle();

        (from y in Enumerable.Range(100, 30) from x in Enumerable.Range(0, 30) select host.FramePixel(x, y))
            .Should().Contain(color => color.B > 128);
    });


    [TestMethod]
    [DataRow(41, 61, StandardCursorType.SizeAll, DisplayName = "On a point")]
    [DataRow(101, 121, StandardCursorType.Cross, DisplayName = "On the image")]
    [DataRow(101, 180, null, DisplayName = "Beside the image")]
    public Task Cursor_ShowsWhatAPressWouldDo(double x, double y, StandardCursorType? expected) => OnPanel(host =>
    {
        SetImage(host.Panel, 100, 50);
        host.Settle();
        host.Panel.PointsTool.Points = [host.Panel.MapDisplayToImage(s_atFirst)];

        host.Window.MouseMove(new Point(x, y));

        host.Panel.Cursor?.ToString().Should().Be(expected?.ToString());
    });


    [TestMethod]
    [DataRow("Points", "Dragging")]
    [DataRow("Points", "Added")]
    [DataRow("Points", "Removed")]
    [DataRow("Mode", "Dragging")]
    [DataRow("Mode", "Added")]
    [DataRow("Mode", "Removed")]
    [DataRow("ClearImage", "Dragging")]
    [DataRow("ClearImage", "Added")]
    [DataRow("ClearImage", "Removed")]
    [DataRow("Remove", "Dragging")]
    [DataRow("Remove", "Added")]
    [DataRow("Remove", "Removed")]
    public Task Handler_MayChangeAnything(string action, string when) => WithPoints(host =>
    {
        bool isOn = true;
        EventHandler<PointsEventArgs> handler = (_, _) => { if (isOn) { Act(host, action); } };
        if (when == "Dragging") { host.Panel.PointsTool.PointsDragging += handler; }
        else { host.Panel.PointsTool.PointsChanged += handler; }

        if (when == "Removed") { Click(host, s_atFirst, MouseButton.Right); }
        else { Drag(host, s_atFree, new Point(121, 141)); }
        host.Settle();

        PointF[] expected = (action, when) switch
        {
            ("Points", _) => [s_setByHandler],
            (_, "Dragging") => [s_first, s_second],
            (_, "Added") => [s_first, s_second, new PointF(60.5f, 70.5f)],
            _ => [s_second],
        };
        host.Panel.PointsTool.Points.Should().Equal(expected);
        host.Panel.MouseMode.Should().Be(action == "Mode" ? ImageMouseMode.None : ImageMouseMode.Points);
        host.Panel.ImageSize.IsEmpty.Should().Be(action == "ClearImage");
        (host.Panel.Parent is null).Should().Be(action == "Remove");

        // The panel can still be used.
        isOn = false;
        ((Decorator)host.Window.Content!).Child = host.Panel;
        host.Panel.MouseMode = ImageMouseMode.Points;
        SetImage(host.Panel, 100, 100);
        host.Panel.PointsTool.Points = [s_first, s_second];
        host.Settle();
        Func<int> opened = AddMenu(host);
        Click(host, s_atFree);
        Click(host, s_atFirst, MouseButton.Right);
        host.Panel.PointsTool.Points.Should().Equal(s_second, s_free);
        opened().Should().Be(0);
        Click(host, new Point(150, 150), MouseButton.Right);
        opened().Should().Be(1);
    });


    /// <summary>What a handler does in the test of handlers that change things.</summary>
    private static void Act(PanelHost host, string action)
    {
        switch (action)
        {
            case "Points": host.Panel.PointsTool.Points = [s_setByHandler]; break;
            case "Mode": host.Panel.MouseMode = ImageMouseMode.None; break;
            case "ClearImage": host.Panel.ClearImage(); break;
            case "Remove": ((Decorator)host.Window.Content!).Child = null; break;
            default: throw new ArgumentException(action, nameof(action));
        }
    }


    private static Task WithPoints(Action<PanelHost> test) => OnPanel(host =>
    {
        host.Panel.PointsTool.Points = [s_first, s_second];
        host.Settle();
        test(host);
    });


    private static Task OnPanel(Action<PanelHost> test) => OnPanel(1, test);


    // The panel is in a Border, so that a test can take it out.
    private static Task OnPanel(double scale, Action<PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(PanelSide, PanelSide, scale);
        host.Window.Content = null;
        host.Window.Content = new Border { Child = host.Panel };
        SetImage(host.Panel, 100, 100);
        host.Panel.MouseMode = ImageMouseMode.Points;
        host.Settle();
        test(host);
        return Task.CompletedTask;
    });


    private static void SetImage(BitmapDisplayPanel panel, int width, int height)
    {
        using var source = new BufferImageSource(
            new byte[width * height], offset: 0, width, height, stride: width, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    /// <summary>Gives the panel a context menu that never really opens.</summary>
    /// <returns>Gives the number of times it has tried to.</returns>
    private static Func<int> AddMenu(PanelHost host)
    {
        int count = 0;
        var menu = new ContextMenu();
        menu.Opening += (_, e) =>
        {
            count++;
            e.Cancel = true;
        };
        host.Panel.ContextMenu = menu;
        return () => count;
    }


    private static void ShouldBeDrawn(PanelHost host, Point position) =>
        host.FramePixel((int)position.X, (int)position.Y).Should().Be(s_lineColor);


    private static void ShouldPan(PanelHost host)
    {
        Rect before = host.Panel.PaintRect;

        Drag(host, new Point(100, 100), new Point(120, 110));

        host.Panel.PaintRect.X.Should().BeApproximately(before.X + 20, 0.001);
        host.Panel.PaintRect.Y.Should().BeApproximately(before.Y + 10, 0.001);
    }


    private static void Click(PanelHost host, Point position, MouseButton button = MouseButton.Left)
    {
        host.Window.MouseDown(position, button);
        host.Window.MouseUp(position, button);
    }


    private static void RightClickWithLeftHeld(PanelHost host, Point position)
    {
        Move(host, position);
        host.Window.MouseDown(position, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        host.Window.MouseUp(position, MouseButton.Right, RawInputModifiers.LeftMouseButton);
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


    private static void PressKey(PanelHost host, Key key) =>
        host.Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);


    private static Log Listen(PanelHost host)
    {
        var log = new Log([], []);
        host.Panel.PointsTool.PointsDragging += (_, e) => log.Dragging.Add(e);
        host.Panel.PointsTool.PointsChanged += (_, e) => log.Changed.Add(e);
        return log;
    }


    /// <summary>What the two events reported.</summary>
    private sealed record Log(List<PointsEventArgs> Dragging, List<PointsEventArgs> Changed);


    private sealed class ViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public IReadOnlyList<PointF> Points
        {
            get;
            set { field = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Points))); }
        }
        = [];
    }
}

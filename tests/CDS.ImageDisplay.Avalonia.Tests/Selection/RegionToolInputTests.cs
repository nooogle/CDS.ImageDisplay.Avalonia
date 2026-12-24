using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Selection;
using CDS.ImageDisplay.Tests.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using Rectangle = System.Drawing.Rectangle;

namespace CDS.ImageDisplay.Tests.Selection;

/// <summary>
/// Tests of <see cref="RegionTool"/> with the region drawn, moved and resized by hand, and of the cursor.
/// </summary>
/// <remarks>
/// Unless a test says otherwise, a black 100 × 100 image fills a 200 × 200 panel, at two units per image pixel,
/// and the mode is <see cref="ImageMouseMode.Region"/>. <see cref="s_region"/> covers (20, 40) to (80, 120) on
/// the panel.
/// </remarks>
[TestClass]
[TestCategory("Selection")]
public sealed class RegionToolInputTests
{
    private static readonly Rectangle s_region = new(10, 20, 30, 40);

    // A drag that starts off s_region, and the region it draws.
    private static readonly Point s_from = new(120, 40);
    private static readonly Point s_to = new(180, 100);
    private static readonly Rectangle s_drawn = new(60, 20, 30, 30);

    private static readonly Rectangle s_setByHandler = new(1, 2, 3, 4);
    private static readonly Color s_lineColor = Color.FromArgb(Color.DeepSkyBlue.ToArgb());


    [TestMethod]
    public Task Drag_OffTheRegion_DrawsANewOne() => WithRegion(host =>
    {
        Log log = Listen(host);

        Drag(host, s_from, s_to);

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        log.Dragging.Should().Equal(new Rectangle(60, 20, 15, 15), s_drawn);
        log.Changed.Should().Equal(s_drawn);
    });


    [TestMethod]
    public Task Drag_UpAndLeft_DrawsTheSameRegion() => WithRegion(host =>
    {
        Drag(host, s_to, s_from);

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
    });


    [TestMethod]
    public Task Drag_FromBesideTheImage_StartsAtItsEdge() => OnPanel(host =>
    {
        SetImage(host.Panel, 100, 50);
        host.Settle();

        Drag(host, new Point(20, 10), new Point(80, 100));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(10, 0, 30, 25));
    });


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task Drag_WhollyBesideTheImage_KeepsTheOldRegion(bool hasRegion) => OnPanel(host =>
    {
        Rectangle? region = hasRegion ? new Rectangle(10, 20, 20, 40) : null;
        SetImage(host.Panel, 40, 100);
        host.Panel.RegionTool.Region = region;
        host.Settle();
        Log log = Listen(host);

        // The image covers 60 to 140 across.
        Drag(host, new Point(5, 50), new Point(30, 150));
        Drag(host, new Point(195, 50), new Point(170, 150));

        host.Panel.RegionTool.Region.Should().Be(region);
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Drag_OntoTheImageAndOffAgain_KeepsTheOldRegion() => OnPanel(host =>
    {
        var region = new Rectangle(10, 60, 20, 30);
        SetImage(host.Panel, 40, 100);
        host.Panel.RegionTool.Region = region;
        host.Settle();
        Log log = Listen(host);

        host.Window.MouseDown(new Point(30, 20), MouseButton.Left);
        Move(host, new Point(80, 60));
        Move(host, new Point(40, 60));
        Release(host, new Point(40, 60));

        host.Panel.RegionTool.Region.Should().Be(region);
        log.Dragging.Should().Equal(new Rectangle(0, 10, 10, 20), region);
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Drag_Inside_MovesIt() => WithRegion(host =>
    {
        Log log = Listen(host);

        Drag(host, new Point(50, 80), new Point(70, 90));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(20, 25, 30, 40));
        log.Changed.Should().Equal(new Rectangle(20, 25, 30, 40));
    });


    [TestMethod]
    public Task Drag_InsidePastTheEdge_KeepsItsSize() => WithRegion(host =>
    {
        Drag(host, new Point(50, 80), new Point(450, 80));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(70, 20, 30, 40));
    });


    [TestMethod]
    [DataRow(17, 80, 20, 20, 20, 40, DisplayName = "Left")]
    [DataRow(83, 80, 10, 20, 40, 40, DisplayName = "Right")]
    [DataRow(50, 37, 10, 30, 30, 30, DisplayName = "Top")]
    [DataRow(50, 123, 10, 20, 30, 50, DisplayName = "Bottom")]
    [DataRow(17, 37, 20, 30, 20, 30, DisplayName = "Top left")]
    [DataRow(83, 37, 10, 30, 40, 30, DisplayName = "Top right")]
    [DataRow(17, 123, 20, 20, 20, 50, DisplayName = "Bottom left")]
    [DataRow(83, 123, 10, 20, 40, 50, DisplayName = "Bottom right")]
    public Task Drag_EachEdgeAndCorner_ResizesIt(double x, double y, int left, int top, int width, int height) => WithRegion(host =>
    {
        Log log = Listen(host);
        var from = new Point(x, y);

        host.Window.MouseDown(from, MouseButton.Left);
        Move(host, from);
        log.Dragging.Should().BeEmpty();
        Move(host, from + new Vector(20, 20));
        Release(host, from + new Vector(20, 20));

        // A jump of the edge to the pointer on grabbing would add 1.5 pixels to the 10.
        host.Panel.RegionTool.Region.Should().Be(new Rectangle(left, top, width, height));
    });


    [TestMethod]
    public Task Drag_EdgePastItsOpposite_Flips() => WithRegion(host =>
    {
        Drag(host, new Point(80, 80), new Point(10, 80));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(5, 20, 5, 40));
    });


    [TestMethod]
    public Task Drag_EdgeOntoItsOpposite_KeepsOnePixel() => WithRegion(host =>
    {
        Drag(host, new Point(80, 80), new Point(20, 80));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(10, 20, 1, 40));
    });


    [TestMethod]
    public Task Drag_AlongTheFarEdgeOfTheImage_KeepsOnePixelInside() => OnPanel(host =>
    {
        SetImage(host.Panel, 100, 50);
        host.Settle();

        // From the last row of pixels to below the image, so that both ends are nearest to its bottom edge.
        Drag(host, new Point(20, 149.6), new Point(80, 180));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(10, 49, 30, 1));
    });


    [TestMethod]
    public Task Drag_InsideASmallRegion_MovesIt() => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = new Rectangle(10, 10, 5, 5);

        Drag(host, new Point(25, 25), new Point(45, 25));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(20, 10, 5, 5));
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Click_MovingTwoUnits_IsNotADrag(bool onTheRegion) => WithRegion(host =>
    {
        Log log = Listen(host);
        Point from = onTheRegion ? new Point(50, 80) : s_from;

        Drag(host, from, from + new Vector(2, 0));

        log.Dragging.Should().BeEmpty();
        if (onTheRegion)
        {
            host.Panel.RegionTool.Region.Should().Be(s_region);
            log.Changed.Should().BeEmpty();
        }
        else
        {
            host.Panel.RegionTool.Region.Should().BeNull();
            log.Changed.Should().Equal((Rectangle?)null);
        }
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Drag_AtScale_DrawsTheSameRegion(double scale) => OnPanel(host =>
    {
        Drag(host, s_from, s_to);

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
    }, scale);


    [TestMethod]
    [DataRow(49.6f, 50.4f, 50, DisplayName = "Within one pixel, its edge being nearest to both ends")]
    [DataRow(50.4f, 50.6f, 50, DisplayName = "Across the middle of a pixel")]
    [DataRow(50.1f, 50.3f, 50, DisplayName = "Near the start of a pixel")]
    [DataRow(49.9f, 49.7f, 49, DisplayName = "Near the end of a pixel")]
    public Task Drag_AtZoom200_CanSelectOnePixel(float from, float to, int expected) => OnPanel(host =>
    {
        host.Panel.Zoom = 200;
        host.Settle();

        Drag(host, OnThePanel(from), OnThePanel(to));

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(expected, expected, 1, 1));

        Point OnThePanel(float position) =>
            host.Panel.MapImageToDisplay(new PointF(position, position), DisplayPixelAlign.TopLeft);
    });


    [TestMethod]
    public Task Drag_WheelInTheMiddle_FollowsThePointer() => OnPanel(host =>
    {
        var last = new Point(170, 90);
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, new Point(150, 70));

        host.Window.MouseWheel(new Point(150, 70), new Vector(0, 2), RawInputModifiers.LeftMouseButton);
        Move(host, last);
        PointF pointer = host.Panel.MapDisplayToImage(last);
        Release(host, last);

        host.Panel.Zoom.Should().BeGreaterThan(2.5);
        host.Panel.RegionTool.Region.Should().Be(
            Rectangle.FromLTRB(60, 20, (int)Math.Round(pointer.X), (int)Math.Round(pointer.Y)));
    });


    [TestMethod]
    public Task Drag_DoesNotChangeTheProperty_UntilItEnds() => WithRegion(host =>
    {
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, s_to);
        host.Panel.RegionTool.Region.Should().Be(s_region);

        Release(host, s_to);
        host.Panel.RegionTool.Region.Should().Be(s_drawn);
    });


    [TestMethod]
    public Task Drag_DrawsOnlyTheNewRegion() => WithRegion(host =>
    {
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, s_to);
        host.Settle();

        host.FramePixel(120, 70).Should().Be(s_lineColor);
        host.FramePixel(20, 60).Should().NotBe(s_lineColor);

        PressKey(host, Key.Escape);
        host.Settle();
        host.FramePixel(120, 70).Should().NotBe(s_lineColor);
        host.FramePixel(20, 60).Should().Be(s_lineColor);
    });


    [TestMethod]
    public Task Drag_WhileFramesArrive_CarriesOn() => WithRegion(host =>
    {
        Log log = Listen(host);

        host.Window.MouseDown(s_from, MouseButton.Left);
        SetImage(host.Panel, 100, 100);
        Move(host, new Point(150, 70));
        SetImage(host.Panel, 100, 100);
        host.Settle();
        Move(host, s_to);
        SetImage(host.Panel, 100, 100);
        Release(host, s_to);

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        log.Changed.Should().Equal(s_drawn);
    });


    [TestMethod]
    public Task Drag_ReleaseWasLost_EndsAtTheNextMove() => WithRegion(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, s_to);

        host.Window.MouseMove(new Point(190, 110));
        host.Window.MouseMove(new Point(195, 115));

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        log.Changed.Should().Equal(s_drawn);
    });


    [TestMethod]
    public Task Drag_LeftReleasedWhileRightIsHeld_Ends() => WithRegion(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_from, MouseButton.Left);
        host.Window.MouseDown(s_from, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        host.Window.MouseMove(s_to, RawInputModifiers.LeftMouseButton | RawInputModifiers.RightMouseButton);

        host.Window.MouseUp(s_to, MouseButton.Left, RawInputModifiers.RightMouseButton);

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        host.Window.MouseMove(new Point(190, 110), RawInputModifiers.RightMouseButton);
        host.Window.MouseUp(new Point(190, 110), MouseButton.Right);
        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        log.Changed.Should().Equal(s_drawn);
    });


    [TestMethod]
    [DynamicData(nameof(Interruptions))]
    public Task Drag_Interrupted_KeepsTheOldRegion(string interruption) => WithRegion(host =>
    {
        Log log = Listen(host);
        Action undo = InterruptADrag(host, interruption);
        Rectangle kept = interruption == "Another image size" ? new Rectangle(10, 20, 30, 20) : s_region;

        host.Panel.RegionTool.Region.Should().Be(kept);
        log.Dragging.Clear();
        Move(host, new Point(150, 60));
        Release(host, new Point(150, 60));
        host.Panel.RegionTool.Region.Should().Be(kept);
        log.Dragging.Should().BeEmpty();
        log.Changed.Should().BeEmpty();

        undo();
        host.Settle();
        Drag(host, s_from, s_to);
        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        log.Changed.Should().Equal(s_drawn);
    });


    [TestMethod]
    [DynamicData(nameof(Interruptions))]
    public Task Drag_Interrupted_ReportsTheOldRegion(string interruption) => WithRegion(host =>
    {
        Log log = Listen(host);

        InterruptADrag(host, interruption);

        if (interruption is "Escape" or "Capture lost" or "Panel disabled" or "Parent hidden")
        {
            log.Dragging.Should().Equal(new Rectangle(60, 20, 15, 15), s_region);
        }
        else
        {
            log.Dragging.Should().Equal(new Rectangle(60, 20, 15, 15));
        }
    });


    [TestMethod]
    [DataRow("Panel disabled")]
    [DataRow("Parent hidden")]
    public Task Drag_InterruptedThenReleasedWithoutAMove_KeepsTheOldRegion(string interruption) => WithRegion(host =>
    {
        Log log = Listen(host);
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, s_to);

        Interrupt(host, interruption, pointer: null);
        Release(host, s_to);

        host.Panel.RegionTool.Region.Should().Be(s_region);
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task Drag_RegionSetFromCode_TheNewOneWins(bool sameAsBefore) => WithRegion(host =>
    {
        Log log = Listen(host);
        Rectangle set = sameAsBefore ? s_region : s_setByHandler;
        IPointer? pointer = null;
        host.Panel.ImagePointerPressed += (_, e) => pointer = e.PointerEvent.Pointer;
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, new Point(150, 70));

        host.Panel.RegionTool.Region = set;
        Move(host, s_to);
        pointer!.Captured.Should().BeNull("the panel notices that the tool has given up the drag");
        Release(host, s_to);

        host.Panel.RegionTool.Region.Should().Be(set);
        log.Dragging.Should().ContainSingle();
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Escape_DuringADrag_DoesNotCloseADialog(bool focusable) => InADialog((host, clicks) =>
    {
        // Without the keyboard focus, the panel must still see the key before the dialog does.
        host.Panel.Focusable = focusable;
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, s_to);

        PressKey(host, Key.Escape);
        clicks().Should().Be(0);

        Release(host, s_to);
        host.Panel.RegionTool.Region.Should().Be(s_region);
        PressKey(host, Key.Escape);
        clicks().Should().Be(1);
    });


    [TestMethod]
    public Task Escape_Otherwise_ReachesTheDialog() => InADialog((host, clicks) =>
    {
        host.Panel.Focus().Should().BeTrue();

        PressKey(host, Key.Escape);

        clicks().Should().Be(1);
    });


    [TestMethod]
    [DataRow("Region", false)]
    [DataRow("Region", true)]
    [DataRow("Mode", false)]
    [DataRow("Mode", true)]
    [DataRow("ClearImage", false)]
    [DataRow("ClearImage", true)]
    [DataRow("Remove", false)]
    [DataRow("Remove", true)]
    public Task Handler_MayChangeAnything(string action, bool inChanged) => WithRegion(host =>
    {
        bool isOn = true;
        EventHandler<RegionEventArgs> handler = (_, _) => { if (isOn) { Act(host, action); } };
        if (inChanged) { host.Panel.RegionTool.RegionChanged += handler; }
        else { host.Panel.RegionTool.RegionDragging += handler; }

        Drag(host, s_from, s_to);
        host.Settle();

        host.Panel.RegionTool.Region.Should().Be(action == "Region" ? s_setByHandler : inChanged ? s_drawn : s_region);
        ShouldBeDone(host, action);

        isOn = false;
        Restore(host);
        host.Panel.RegionTool.Region = s_region;
        Drag(host, s_from, s_to);
        host.Panel.RegionTool.Region.Should().Be(s_drawn);
    });


    [TestMethod]
    [DataRow("Mode", false)]
    [DataRow("Mode", true)]
    [DataRow("ClearImage", false)]
    [DataRow("ClearImage", true)]
    [DataRow("Remove", false)]
    [DataRow("Remove", true)]
    public Task PointerEventHandler_MayChangeAnything(string action, bool inReleased) => WithRegion(host =>
    {
        bool isOn = true;
        EventHandler<ImagePointerEventArgs> handler = (_, _) => { if (isOn) { Act(host, action); } };
        if (inReleased) { host.Panel.ImagePointerReleased += handler; }
        else { host.Panel.ImagePointerPressed += handler; }

        Drag(host, s_from, s_to);
        host.Settle();

        host.Panel.RegionTool.Region.Should().Be(inReleased ? s_drawn : s_region);
        ShouldBeDone(host, action);

        isOn = false;
        Restore(host);
        Rect view = host.Panel.PaintRect;
        host.Panel.RegionTool.Region = s_region;
        Drag(host, s_from, s_to);
        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        host.Panel.PaintRect.Should().Be(view);
    });


    // The capture is released before the region changes, so this handler comes between the two.
    [TestMethod]
    [DataRow("Region")]
    [DataRow("Mode")]
    [DataRow("ClearImage")]
    [DataRow("Remove")]
    public Task CaptureLostHandler_AtTheEndOfADrag_MayChangeAnything(string action) => WithRegion(host =>
    {
        bool isOn = true;
        host.Panel.PointerCaptureLost += (_, _) => { if (isOn) { Act(host, action); } };

        Drag(host, s_from, s_to);
        host.Settle();

        host.Panel.RegionTool.Region.Should().Be(action switch
        {
            "Region" => s_setByHandler,
            "ClearImage" => s_region,
            _ => s_drawn,
        });
        ShouldBeDone(host, action);

        isOn = false;
        Restore(host);
        host.Panel.RegionTool.Region = s_region;
        Drag(host, s_from, s_to);
        host.Panel.RegionTool.Region.Should().Be(s_drawn);
    });


    [TestMethod]
    public Task Handler_OfRegionChanged_SeesTheDragFinished() => WithRegion(host =>
    {
        IPointer? pointer = null;
        var seen = new List<(Rectangle? Region, IInputElement? Captured)>();
        host.Panel.ImagePointerPressed += (_, e) => pointer = e.PointerEvent.Pointer;
        host.Panel.RegionTool.RegionChanged += (_, _) => seen.Add((host.Panel.RegionTool.Region, pointer!.Captured));

        Drag(host, s_from, s_to);

        seen.Should().Equal((s_drawn, null));
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task LockedOrHidden_LeftDragPans(bool locked) => WithRegion(host =>
    {
        if (locked) { host.Panel.RegionTool.IsLocked = true; }
        else { host.Panel.RegionTool.IsVisible = false; }
        Rect before = host.Panel.PaintRect;

        Drag(host, new Point(50, 80), new Point(70, 90));

        host.Panel.PaintRect.X.Should().BeApproximately(before.X + 20, 0.001);
        host.Panel.PaintRect.Y.Should().BeApproximately(before.Y + 10, 0.001);
        host.Panel.RegionTool.Region.Should().Be(s_region);
    });


    [TestMethod]
    public Task ViewLocked_RegionCanStillBeDrawn() => OnPanel(host =>
    {
        host.Panel.IsViewLocked = true;

        Drag(host, s_from, s_to);

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
    });


    [TestMethod]
    [DataRow(Key.Left, RawInputModifiers.None, 9, 20, 30, 40)]
    [DataRow(Key.Right, RawInputModifiers.None, 11, 20, 30, 40)]
    [DataRow(Key.Up, RawInputModifiers.None, 10, 19, 30, 40)]
    [DataRow(Key.Down, RawInputModifiers.None, 10, 21, 30, 40)]
    [DataRow(Key.Left, RawInputModifiers.Shift, 10, 20, 29, 40)]
    [DataRow(Key.Right, RawInputModifiers.Shift, 10, 20, 31, 40)]
    [DataRow(Key.Up, RawInputModifiers.Shift, 10, 20, 30, 39)]
    [DataRow(Key.Down, RawInputModifiers.Shift, 10, 20, 30, 41)]
    [DataRow(Key.Right, RawInputModifiers.Control, 20, 20, 30, 40)]
    [DataRow(Key.Down, RawInputModifiers.Meta, 10, 30, 30, 40)]
    [DataRow(Key.Left, RawInputModifiers.Shift | RawInputModifiers.Control, 10, 20, 20, 40)]
    [DataRow(Key.Down, RawInputModifiers.Shift | RawInputModifiers.Meta, 10, 20, 30, 50)]
    public Task Arrows_MoveOrResize(Key key, RawInputModifiers modifiers, int x, int y, int width, int height) => WithRegion(host =>
    {
        Log log = Listen(host);
        host.Panel.Focus().Should().BeTrue();

        PressKey(host, key, modifiers).Should().BeTrue();

        host.Panel.RegionTool.Region.Should().Be(new Rectangle(x, y, width, height));
        log.Changed.Should().Equal(new Rectangle(x, y, width, height));
        log.Dragging.Should().BeEmpty();
    });


    [TestMethod]
    [DataRow(Key.Left, RawInputModifiers.Control, 5, 5, 10, 10, 0, 5, 10, 10)]
    [DataRow(Key.Down, RawInputModifiers.Control, 5, 85, 10, 10, 5, 90, 10, 10)]
    [DataRow(Key.Right, RawInputModifiers.Control | RawInputModifiers.Shift, 85, 5, 10, 10, 85, 5, 15, 10)]
    [DataRow(Key.Up, RawInputModifiers.Control | RawInputModifiers.Shift, 5, 5, 10, 5, 5, 5, 10, 1)]
    public Task Arrows_AtALimit_StopThere(
        Key key, RawInputModifiers modifiers, int x, int y, int width, int height, int x2, int y2, int width2, int height2) => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = new Rectangle(x, y, width, height);
        host.Panel.Focus().Should().BeTrue();
        Log log = Listen(host);
        var limit = new Rectangle(x2, y2, width2, height2);

        PressKey(host, key, modifiers).Should().BeTrue();
        host.Panel.RegionTool.Region.Should().Be(limit);
        log.Changed.Should().Equal(limit);

        PressKey(host, key, modifiers).Should().BeTrue();
        host.Panel.RegionTool.Region.Should().Be(limit);
        log.Changed.Should().ContainSingle();
    });


    [TestMethod]
    [DataRow("No region")]
    [DataRow("Locked")]
    [DataRow("Hidden")]
    [DataRow("Another mode")]
    public Task Arrows_NoRegionLockedOrHidden_AreNotHandled(string reason) => WithRegion(host =>
    {
        switch (reason)
        {
            case "No region": host.Panel.RegionTool.Clear(); break;
            case "Locked": host.Panel.RegionTool.IsLocked = true; break;
            case "Hidden": host.Panel.RegionTool.IsVisible = false; break;
            default: host.Panel.MouseMode = ImageMouseMode.Custom; break;
        }

        Rectangle? before = host.Panel.RegionTool.Region;
        Log log = Listen(host);
        host.Panel.Focus().Should().BeTrue();

        PressKey(host, Key.Left).Should().BeFalse();

        host.Panel.RegionTool.Region.Should().Be(before);
        log.Changed.Should().BeEmpty();
    });


    [TestMethod]
    public Task Arrows_WithAlt_AreLeftToTheApp() => WithRegion(host =>
    {
        host.Panel.Focus().Should().BeTrue();

        PressKey(host, Key.Left, RawInputModifiers.Alt).Should().BeFalse();

        host.Panel.RegionTool.Region.Should().Be(s_region);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Arrows_DuringADrag_DoNothing(bool hadARegion) => OnPanel(host =>
    {
        Rectangle? before = hadARegion ? s_region : null;
        host.Panel.RegionTool.Region = before;
        host.Settle();
        Log log = Listen(host);
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, new Point(150, 70));

        PressKey(host, Key.Left).Should().BeTrue("the key must not move the keyboard focus");
        host.Panel.RegionTool.Region.Should().Be(before);
        Move(host, s_to);
        Release(host, s_to);

        host.Panel.RegionTool.Region.Should().Be(s_drawn);
        log.Changed.Should().Equal(s_drawn);
    });


    [TestMethod]
    [DataRow(50, 80, StandardCursorType.SizeAll)]
    [DataRow(17, 80, StandardCursorType.SizeWestEast)]
    [DataRow(83, 80, StandardCursorType.SizeWestEast)]
    [DataRow(50, 37, StandardCursorType.SizeNorthSouth)]
    [DataRow(50, 123, StandardCursorType.SizeNorthSouth)]
    [DataRow(17, 37, StandardCursorType.TopLeftCorner)]
    [DataRow(83, 37, StandardCursorType.TopRightCorner)]
    [DataRow(17, 123, StandardCursorType.BottomLeftCorner)]
    [DataRow(83, 123, StandardCursorType.BottomRightCorner)]
    [DataRow(150, 80, StandardCursorType.Cross)]
    [DataRow(5, 80, StandardCursorType.Cross)]
    public Task Cursor_ShowsWhatAPressWouldDo(double x, double y, StandardCursorType expected) => WithRegion(host =>
    {
        host.Window.MouseMove(new Point(x, y));

        CursorName(host).Should().Be(expected.ToString());
    });


    [TestMethod]
    public Task Cursor_DuringADrag_StaysTheSame() => WithRegion(host =>
    {
        host.Window.MouseDown(new Point(83, 80), MouseButton.Left);
        Move(host, new Point(150, 180));
        CursorName(host).Should().Be(nameof(StandardCursorType.SizeWestEast));

        Release(host, new Point(150, 180));
        CursorName(host).Should().Be(nameof(StandardCursorType.Cross));
    });


    [TestMethod]
    [DataRow("Mode")]
    [DataRow("Locked")]
    [DataRow("Space")]
    [DataRow("ClearImage")]
    public Task Cursor_SetByTheApp_ComesBack(string reason) => WithRegion(host =>
    {
        host.Panel.Cursor = new Cursor(StandardCursorType.Help);
        host.Window.MouseMove(new Point(50, 80));
        CursorName(host).Should().Be(nameof(StandardCursorType.SizeAll));

        // Without moving the pointer.
        switch (reason)
        {
            case "Mode": host.Panel.MouseMode = ImageMouseMode.None; break;
            case "Locked": host.Panel.RegionTool.IsLocked = true; break;
            case "ClearImage": host.Panel.ClearImage(); break;
            default: host.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " "); break;
        }

        CursorName(host).Should().Be(nameof(StandardCursorType.Help));
        host.Window.MouseMove(new Point(52, 80));
        CursorName(host).Should().Be(nameof(StandardCursorType.Help));

        switch (reason)
        {
            case "Mode": host.Panel.MouseMode = ImageMouseMode.Region; break;
            case "Locked": host.Panel.RegionTool.IsLocked = false; break;
            case "ClearImage": SetImage(host.Panel, 100, 100); break;
            default: host.Window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " "); break;
        }

        CursorName(host).Should().Be(nameof(StandardCursorType.SizeAll));
    });


    // Avalonia throws if anything is invalidated during Render, and then the window stops drawing.
    [TestMethod]
    public Task Cursor_ChangedInsideAPaintHook_IsSafe() => WithRegion(host =>
    {
        host.Window.MouseMove(new Point(50, 80));
        CursorName(host).Should().Be(nameof(StandardCursorType.SizeAll));
        host.Panel.PaintOver += (_, _) => host.Panel.RegionTool.Region = s_drawn;
        host.Panel.InvalidateVisual();
        host.Settle();
        host.FramePixel(0, 0);
        CursorName(host).Should().Be(nameof(StandardCursorType.Cross));

        host.Settle();
        host.FramePixel(120, 70).Should().Be(s_lineColor);
    });


    public static IEnumerable<object[]> Interruptions =>
    [
        ["Escape"], ["Capture lost"], ["ClearImage"], ["Another image size"], ["Mode"], ["Locked"], ["Hidden"],
        ["Panel disabled"], ["Parent hidden"],
    ];


    /// <summary>
    /// Starts to draw a region at <see cref="s_from"/>, interrupts that and moves the pointer once more.
    /// </summary>
    /// <returns>Undoes the interruption.</returns>
    private static Action InterruptADrag(PanelHost host, string interruption)
    {
        IPointer? pointer = null;
        host.Panel.ImagePointerPressed += (_, e) => pointer = e.PointerEvent.Pointer;
        host.Window.MouseDown(s_from, MouseButton.Left);
        Move(host, new Point(150, 70));

        Action undo = Interrupt(host, interruption, pointer);
        Move(host, s_to);
        return undo;
    }


    private static Action Interrupt(PanelHost host, string interruption, IPointer? pointer)
    {
        BitmapDisplayPanel panel = host.Panel;

        switch (interruption)
        {
            case "Escape":
                PressKey(host, Key.Escape);
                return () => { };
            case "Capture lost":
                pointer!.Capture(null);
                return () => { };
            case "ClearImage":
                panel.ClearImage();
                return () => SetImage(panel, 100, 100);
            case "Another image size":
                SetImage(panel, 50, 40);
                return () => SetImage(panel, 100, 100);
            case "Mode":
                panel.MouseMode = ImageMouseMode.None;
                return () => panel.MouseMode = ImageMouseMode.Region;
            case "Locked":
                panel.RegionTool.IsLocked = true;
                return () => panel.RegionTool.IsLocked = false;
            case "Hidden":
                panel.RegionTool.IsVisible = false;
                return () => panel.RegionTool.IsVisible = true;
            case "Panel disabled":
                panel.IsEnabled = false;
                return () => panel.IsEnabled = true;
            case "Parent hidden":
                var parent = (Control)panel.Parent!;
                parent.IsVisible = false;
                return () => parent.IsVisible = true;
            default:
                throw new ArgumentException(interruption, nameof(interruption));
        }
    }


    /// <summary>What a handler does in the tests of handlers that change things.</summary>
    private static void Act(PanelHost host, string action)
    {
        switch (action)
        {
            case "Region": host.Panel.RegionTool.Region = s_setByHandler; break;
            case "Mode": host.Panel.MouseMode = ImageMouseMode.None; break;
            case "ClearImage": host.Panel.ClearImage(); break;
            case "Remove": ((Decorator)host.Window.Content!).Child = null; break;
            default: throw new ArgumentException(action, nameof(action));
        }
    }


    private static void ShouldBeDone(PanelHost host, string action)
    {
        host.Panel.MouseMode.Should().Be(action == "Mode" ? ImageMouseMode.None : ImageMouseMode.Region);
        host.Panel.ImageSize.IsEmpty.Should().Be(action == "ClearImage");
        (host.Panel.Parent is null).Should().Be(action == "Remove");
    }


    private static void Restore(PanelHost host)
    {
        ((Decorator)host.Window.Content!).Child = host.Panel;
        host.Panel.MouseMode = ImageMouseMode.Region;
        SetImage(host.Panel, 100, 100);
        host.Settle();
    }


    private static Task WithRegion(Action<PanelHost> test) => OnPanel(host =>
    {
        host.Panel.RegionTool.Region = s_region;
        host.Settle();
        test(host);
    });


    private static Task OnPanel(Action<PanelHost> test, double scale = 1) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(200, 200, scale);
        host.Window.Content = null;
        host.Window.Content = new Border { Child = host.Panel };
        SetImage(host.Panel, 100, 100);
        host.Panel.MouseMode = ImageMouseMode.Region;
        host.Settle();
        test(host);
        return Task.CompletedTask;
    });


    /// <summary>Runs a test beside a Cancel button, which Escape clicks.</summary>
    private static Task InADialog(Action<PanelHost, Func<int>> test) => WithRegion(host =>
    {
        int clicks = 0;
        var cancel = new Button { IsCancel = true };
        cancel.Click += (_, _) => clicks++;
        ((Decorator)host.Window.Content!).Child = null;
        host.Window.Content = new Grid { Children = { cancel, host.Panel } };
        host.Settle();
        test(host, () => clicks);
    });


    private static void SetImage(BitmapDisplayPanel panel, int width, int height)
    {
        byte[] pixels = new byte[width * height];
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        panel.SetImage(source);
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


    /// <summary>Presses and releases a key, and returns whether the press was handled.</summary>
    private static bool PressKey(PanelHost host, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        bool handled = false;
        EventHandler<KeyEventArgs> watch = (_, e) => handled = e.Handled;
        host.Window.AddHandler(InputElement.KeyDownEvent, watch, handledEventsToo: true);
        host.Window.KeyPress(key, modifiers, PhysicalKey.None, null);
        host.Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        host.Window.RemoveHandler(InputElement.KeyDownEvent, watch);
        return handled;
    }


    private static string? CursorName(PanelHost host) => host.Panel.Cursor?.ToString();


    private static Log Listen(PanelHost host)
    {
        var log = new Log([], []);
        host.Panel.RegionTool.RegionDragging += (_, e) => log.Dragging.Add(e.Region);
        host.Panel.RegionTool.RegionChanged += (_, e) => log.Changed.Add(e.Region);
        return log;
    }


    /// <summary>The regions reported by the two events.</summary>
    private sealed record Log(List<Rectangle?> Dragging, List<Rectangle?> Changed);
}

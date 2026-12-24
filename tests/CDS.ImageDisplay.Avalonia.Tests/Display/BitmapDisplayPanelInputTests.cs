using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// Tests for changing the view of a <see cref="BitmapDisplayPanel"/> by hand, locking it, and
/// following another panel.
/// </summary>
[TestClass]
[TestCategory("BitmapDisplayPanel")]
public sealed class BitmapDisplayPanelInputTests
{
    // Off centre, so that zooming about the wrong point shows.
    private static readonly Point s_pointer = new(60, 80);


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Wheel_OneNotch_ZoomsBy1Point24AboutThePointer(double scale) => OnPanel(scale, host =>
    {
        double zoomBefore = host.Panel.Zoom;
        PointF before = host.Panel.MapDisplayToImage(s_pointer);

        Wheel(host, 1);

        host.Panel.Zoom.Should().BeApproximately(zoomBefore * 1.24, 1e-5);
        PointF after = host.Panel.MapDisplayToImage(s_pointer);
        after.X.Should().BeApproximately(before.X, 0.01f);
        after.Y.Should().BeApproximately(before.Y, 0.01f);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
    });


    [TestMethod]
    public Task Wheel_WithAMappingScaleFactor_StillZoomsAboutThePointer() => OnPanel(1, host =>
    {
        host.Panel.MapImageToDisplayScaleFactor = 0.5f;
        PointF before = host.Panel.MapDisplayToImage(s_pointer);

        Wheel(host, 1);

        PointF after = host.Panel.MapDisplayToImage(s_pointer);
        after.X.Should().BeApproximately(before.X, 0.01f);
        after.Y.Should().BeApproximately(before.Y, 0.01f);
    });


    [TestMethod]
    public Task Wheel_UpThenDown_ReturnsToTheSameZoom() => OnPanel(1, host =>
    {
        Rect before = host.Panel.PaintRect;

        Wheel(host, 1);
        Wheel(host, -1);

        host.Panel.Zoom.Should().Be(2);
        ShouldBe(host.Panel.PaintRect, before);
    });


    [TestMethod]
    public Task Wheel_TenTenthsOfANotch_EqualsOneNotch() => OnPanel(1, host =>
    {
        for (int i = 0; i < 10; i++) { Wheel(host, 0.1); }

        host.Panel.Zoom.Should().BeApproximately(2.48, 0.001);
    });


    [TestMethod]
    public Task Wheel_ManyTinyDeltasFromZoom1_StillZooms() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 1;

        for (int i = 0; i < 100; i++) { Wheel(host, 0.01); }

        host.Panel.Zoom.Should().BeApproximately(1.24, 0.001);
    });


    [TestMethod]
    public Task Wheel_ManyTinyDeltasFromZoom1DuringLiveVideo_StillZooms() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 1;

        for (int i = 0; i < 100; i++)
        {
            Wheel(host, 0.01);
            SetGreyImage(host.Panel, 100, 50);
        }

        host.Panel.Zoom.Should().BeApproximately(1.24, 0.001);
    });


    [TestMethod]
    [DataRow("nothing", false)]
    [DataRow("same zoom", true)]
    [DataRow("other zoom and back", true)]
    [DataRow("display mode", true)]
    [DataRow("same display mode", true)]
    [DataRow("image size", true)]
    [DataRow("image cleared", true)]
    public Task GestureZoomHiddenByTheSnap_IsForgottenWhenTheAppChangesTheView(string change, bool forgotten) => OnPanel(1, host =>
    {
        BitmapDisplayPanel panel = host.Panel;
        panel.DisplayMode = BitmapDisplayMode.Free;
        panel.Zoom = 1;
        Wheel(host, 0.04); // 1.0086, shown as 1.
        panel.Zoom.Should().Be(1);

        switch (change)
        {
            case "same zoom": panel.Zoom = 1; break;
            case "other zoom and back": panel.Zoom = 3; panel.Zoom = 1; break;
            case "display mode": panel.DisplayMode = BitmapDisplayMode.ActualSizeCentred; break;
            case "same display mode": panel.DisplayMode = BitmapDisplayMode.Free; break;
            case "image size": SetGreyImage(panel, 50, 50); break;
            case "image cleared": panel.ClearImage(); SetGreyImage(panel, 100, 50); break;
        }

        Wheel(host, 0.01); // Enough to pass the snap only when added to the first.

        if (forgotten) { panel.Zoom.Should().Be(1); }
        else { panel.Zoom.Should().BeGreaterThan(1.01); }
    });


    [TestMethod]
    public Task Wheel_RepeatedlyThroughZoom1_DoesNotDrift() => HeadlessTestSession.RunAsync(() =>
    {
        // Centring a 100×50 image in 121×121 puts it on half pixels, so its drawn position is rounded.
        using var host = new PanelHost(121, 121, 1);
        SetGreyImage(host.Panel, 100, 50);
        host.Panel.DisplayMode = BitmapDisplayMode.ActualSizeCentred;
        Wheel(host, 1, new Point(10.3, 20.7));
        Rect before = host.Panel.PaintRect;

        for (int i = 0; i < 50; i++)
        {
            var pointer = new Point(10.3 + i, 100.6 - i);
            Wheel(host, -1, pointer);
            host.Panel.Zoom.Should().Be(1);
            Wheel(host, 1, pointer);
        }

        host.Panel.PaintRect.X.Should().BeApproximately(before.X, 0.01);
        host.Panel.PaintRect.Y.Should().BeApproximately(before.Y, 0.01);
        return Task.CompletedTask;
    });


    [TestMethod]
    [DataRow(10000.0, 200.0)]
    [DataRow(-10000.0, 0.01)]
    public Task Wheel_HugeDelta_StaysWithinLimits(double delta, double expected) => OnPanel(1, host =>
    {
        Wheel(host, delta);

        host.Panel.Zoom.Should().BeApproximately(expected, 1e-6);
    });


    [TestMethod]
    public Task Wheel_BackFromTheLimit_RespondsAtOnce() => OnPanel(1, host =>
    {
        Wheel(host, 10000);
        Wheel(host, 5);
        Wheel(host, -1);

        host.Panel.Zoom.Should().BeApproximately(200 / 1.24, 0.001);
    });


    [TestMethod]
    public Task Wheel_IsHandledOnlyWhenItZooms() => OnPanel(1, host =>
    {
        bool handled = false;
        host.Window.AddHandler(InputElement.PointerWheelChangedEvent, (_, e) => handled = e.Handled, handledEventsToo: true);

        Wheel(host, 1);
        handled.Should().BeTrue();

        host.Panel.DisplayMode = BitmapDisplayMode.FitToWindowCentred;
        host.Window.MouseWheel(s_pointer, new Vector(5, 0));
        handled.Should().BeFalse("a horizontal scroll does nothing");
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);

        host.Panel.Zoom = 200;
        Wheel(host, 1);
        handled.Should().BeFalse("the zoom is at its limit");

        host.Panel.IsViewLocked = true;
        Wheel(host, -1);
        handled.Should().BeFalse("the view is locked");
    });


    [TestMethod]
    [DataRow(0.25, 2.5)]
    [DataRow(-0.25, 1.5)]
    public Task Pinch_ZoomsAboutThePointerByTheMagnification(double magnification, double expected) => OnPanel(1, host =>
    {
        PointF before = host.Panel.MapDisplayToImage(s_pointer);

        bool handled = Pinch(host, magnification);

        handled.Should().BeTrue();
        host.Panel.Zoom.Should().BeApproximately(expected, 1e-6);
        PointF after = host.Panel.MapDisplayToImage(s_pointer);
        after.X.Should().BeApproximately(before.X, 0.01f);
        after.Y.Should().BeApproximately(before.Y, 0.01f);
    });


    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(-3.0)]
    [DataRow(0.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public Task Pinch_UnusableMagnification_DoesNothing(double magnification) => OnPanel(1, host =>
    {
        Pinch(host, magnification).Should().BeFalse();

        host.Panel.Zoom.Should().Be(2);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(2.0)]
    public Task Drag_LeftButton_PansByTheDistanceDragged(double scale) => OnPanel(scale, host =>
    {
        Rect before = host.Panel.PaintRect;

        host.Window.MouseDown(s_pointer, MouseButton.Left);
        Drag(host, s_pointer + new Vector(7, 3));
        Drag(host, s_pointer + new Vector(30, -20));
        host.Window.MouseUp(s_pointer + new Vector(30, -20), MouseButton.Left);
        host.Window.MouseMove(new Point(150, 150));

        ShouldBe(host.Panel.PaintRect, before.Translate(new Vector(30, -20)));
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
    });


    [TestMethod]
    public Task Drag_BeyondThePanel_KeepsPanning() => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(new BitmapDisplayPanel { Width = 100, Height = 100 }, 200, 200, 1);
        SetGreyImage(host.Panel, 100, 50);
        host.Settle();
        Rect before = host.Panel.PaintRect;

        host.Window.MouseDown(new Point(100, 100), MouseButton.Left);
        Drag(host, new Point(190, 195));

        ShouldBe(host.Panel.PaintRect, before.Translate(new Vector(90, 95)));
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task Click_WithoutMoving_KeepsTheMode() => OnPanel(1, host =>
    {
        host.Window.MouseDown(s_pointer, MouseButton.Left);
        Drag(host, s_pointer);
        host.Window.MouseUp(s_pointer, MouseButton.Left);

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
    });


    [TestMethod]
    public Task Drag_RightButton_DoesNothing() => OnPanel(1, host =>
    {
        Rect before = host.Panel.PaintRect;

        host.Window.MouseDown(s_pointer, MouseButton.Right);
        host.Window.MouseMove(new Point(120, 120), RawInputModifiers.RightMouseButton);
        host.Window.MouseUp(new Point(120, 120), MouseButton.Right);

        host.Panel.PaintRect.Should().Be(before);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
    });


    [TestMethod]
    public Task Drag_LeftReleasedWhileRightIsHeld_StopsPanning() => OnPanel(1, host =>
    {
        host.Window.MouseDown(s_pointer, MouseButton.Left);
        Drag(host, new Point(70, 90));
        Rect before = host.Panel.PaintRect;

        // Avalonia reports this as a move, because a button is still pressed.
        host.Window.MouseUp(new Point(70, 90), MouseButton.Left, RawInputModifiers.RightMouseButton);
        host.Window.MouseMove(new Point(120, 120), RawInputModifiers.RightMouseButton);
        Drag(host, new Point(130, 130));

        host.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    public Task Drag_CaptureLost_StopsPanning() => OnPanel(1, host =>
    {
        IPointer? pointer = null;
        host.Window.AddHandler(InputElement.PointerPressedEvent, (_, e) => pointer = e.Pointer, handledEventsToo: true);
        host.Window.MouseDown(s_pointer, MouseButton.Left);
        Drag(host, new Point(70, 90));
        Rect before = host.Panel.PaintRect;

        pointer!.Capture(null);
        Drag(host, new Point(120, 120));
        host.Window.MouseMove(new Point(130, 130));

        host.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    public Task Drag_WithAWheelZoomInTheMiddle_DoesNotJump() => OnPanel(1, host =>
    {
        host.Window.MouseDown(s_pointer, MouseButton.Left);
        PointF grabbed = host.Panel.MapDisplayToImage(s_pointer);

        Drag(host, new Point(70, 90));
        host.Window.MouseWheel(new Point(70, 90), new Vector(0, 1), RawInputModifiers.LeftMouseButton);
        Drag(host, new Point(100, 110));

        PointF underPointer = host.Panel.MapDisplayToImage(new Point(100, 110));
        underPointer.X.Should().BeApproximately(grabbed.X, 0.01f);
        underPointer.Y.Should().BeApproximately(grabbed.Y, 0.01f);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task GestureInACentredMode_ThenAnotherSizeOfImage_ReturnsToTheMode(bool drag) => OnPanel(1, host =>
    {
        if (drag) { DragBy(host, new Vector(10, 10)); } else { Wheel(host, 1); }
        Rect moved = host.Panel.PaintRect;

        SetGreyImage(host.Panel, 100, 50);
        host.Panel.PaintRect.Should().Be(moved, "an image of the same size keeps the view");

        SetGreyImage(host.Panel, 50, 50);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        ShouldBe(host.Panel.PaintRect, new Rect(0, 0, 200, 200));
    });


    [TestMethod]
    public Task CentreImage_AfterAPan_RecentresAndKeepsTheZoom() => OnPanel(1, host =>
    {
        Wheel(host, 1);
        DragBy(host, new Vector(30, -20));
        double zoom = host.Panel.Zoom;

        host.Panel.CentreImage();

        host.Panel.Zoom.Should().Be(zoom);
        ShouldBe(host.Panel.PaintRect, new Rect(-24, 38, 248, 124));
    });


    [TestMethod]
    public Task Locked_WheelAndDrag_DoNothing() => OnPanel(1, host =>
    {
        host.Panel.IsViewLocked = true;
        Rect before = host.Panel.PaintRect;

        Wheel(host, 1);
        Pinch(host, 0.25);
        DragBy(host, new Vector(10, 10));

        host.Panel.PaintRect.Should().Be(before);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);

        host.Panel.Zoom = 3;
        host.Panel.PaintRect.Width.Should().Be(300);
    });


    [TestMethod]
    public Task Locked_DuringADrag_EndsTheDrag() => OnPanel(1, host =>
    {
        host.Window.MouseDown(s_pointer, MouseButton.Left);
        Drag(host, new Point(70, 90));
        Rect before = host.Panel.PaintRect;

        host.Panel.IsViewLocked = true;
        Drag(host, new Point(120, 120));
        host.Panel.IsViewLocked = false;
        Drag(host, new Point(130, 130));

        host.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    public Task NoImage_WheelAndDrag_KeepTheMode() => OnPanel(1, host =>
    {
        host.Panel.ClearImage();
        double zoom = host.Panel.Zoom;

        Wheel(host, 1);
        Pinch(host, 0.25);
        DragBy(host, new Vector(10, 10));

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        host.Panel.Zoom.Should().Be(zoom);
    });


    [TestMethod]
    public Task ViewSource_SourceZoomedOrPanned_FollowerMatches() => OnTwoPanels((source, follower) =>
    {
        Wheel(source, 1);
        follower.Panel.ViewSource = source.Panel;
        ShouldMatch(follower, source);

        Wheel(source, 1);
        ShouldMatch(follower, source);

        DragBy(source, new Vector(13, -9));
        ShouldMatch(follower, source);

        source.Panel.Zoom = 3;
        ShouldMatch(follower, source);

        source.Panel.DisplayMode = BitmapDisplayMode.FitToWindowCentred;
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_PannedByLessThanAPixelAtZoom1_FollowerStillMatchesLater() => OnTwoPanels((source, follower) =>
    {
        source.Panel.Zoom = 1;
        follower.Panel.ViewSource = source.Panel;

        DragBy(source, new Vector(0.4, 0.4)); // Too small to show at zoom 1.
        follower.Panel.ViewSource = null;

        // Zooming both alike shows whether the hidden part of the pan was copied.
        Wheel(source, 1);
        Wheel(follower, 1);
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_SetToNull_StopsFollowing() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Wheel(source, 1);
        Rect before = follower.Panel.PaintRect;

        follower.Panel.ViewSource = null;
        Wheel(source, 1);

        follower.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    public Task ViewSource_ChangedToAnotherPanel_FollowsOnlyThatOne() => OnTwoPanels((first, follower) =>
    {
        using var second = new PanelHost(200, 200, 1);
        SetGreyImage(second.Panel, 100, 50);
        follower.Panel.ViewSource = first.Panel;

        follower.Panel.ViewSource = second.Panel;
        Wheel(second, 1);
        Wheel(first, -1);

        ShouldMatch(follower, second);
    });


    [TestMethod]
    public Task ViewSource_SetToItself_Throws() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Action viaProperty = () => follower.Panel.ViewSource = follower.Panel;
        Action viaSetValue = () => follower.Panel.SetValue(BitmapDisplayPanel.ViewSourceProperty, follower.Panel);

        viaProperty.Should().Throw<ArgumentException>();
        viaSetValue.Should().Throw<ArgumentException>();

        follower.Panel.ViewSource.Should().BeSameAs(source.Panel);
        Wheel(source, 1);
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_FollowerGetsNewImageSize_StillMatches() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Wheel(source, 1);

        SetGreyImage(follower.Panel, 50, 50);

        follower.Panel.Zoom.Should().Be(source.Panel.Zoom);
        ShouldBe(follower.Panel.PaintRect.TopLeft, source.Panel.PaintRect.TopLeft);

        SetGreyImage(follower.Panel, 100, 50);
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_FollowerIsResized_StillMatches() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Wheel(source, 1);

        follower.Resize(300, 260);

        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_AtDifferentScales_MatchesInPhysicalPixels() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Wheel(source, 1);

        follower.SetScale(2);

        Rect sourceRect = source.Panel.PaintRect;
        follower.Panel.Zoom.Should().Be(source.Panel.Zoom);
        ShouldBe(follower.Panel.PaintRect, new Rect(sourceRect.X / 2, sourceRect.Y / 2, sourceRect.Width / 2, sourceRect.Height / 2));
    });


    [TestMethod]
    public Task ViewSource_EitherPanelWithoutAnImage_MatchesOnceBothHaveOne() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Wheel(source, 1);
        Rect before = follower.Panel.PaintRect;

        source.Panel.ClearImage();
        follower.Panel.PaintRect.Should().Be(before, "a source with no image has no view to follow");

        SetGreyImage(source.Panel, 100, 50);
        ShouldMatch(follower, source);

        follower.Panel.ClearImage();
        Wheel(source, 1);
        SetGreyImage(follower.Panel, 100, 50);
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_FollowersOwnGesture_LastsUntilTheSourceChanges() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        DragBy(follower, new Vector(10, 10));
        Rect own = follower.Panel.PaintRect;
        own.Should().NotBe(source.Panel.PaintRect);

        SetGreyImage(follower.Panel, 100, 50);
        SetGreyImage(source.Panel, 100, 50);
        follower.Panel.PaintRect.Should().Be(own, "new images of the same size are not a change of view");

        Wheel(source, 1);
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_LockedFollower_StillFollows() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.IsViewLocked = true;
        follower.Panel.ViewSource = source.Panel;

        Wheel(follower, 1);
        ShouldMatch(follower, source);

        Wheel(source, 1);
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_CopiedView_ReplacesGestureZoomHiddenByTheSnap() => OnTwoPanels((source, follower) =>
    {
        source.Panel.Zoom = 1;
        follower.Panel.Zoom = 1;
        DragBy(source, new Vector(10, 10));
        Wheel(follower, 0.04);

        follower.Panel.ViewSource = source.Panel;
        Wheel(follower, 0.01);

        follower.Panel.Zoom.Should().Be(1);
    });


    [TestMethod]
    public Task ViewSource_StoppedAfterFollowing_NextSizeOfImageIsFitted() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Wheel(source, 1);
        follower.Panel.ViewSource = null;

        SetGreyImage(follower.Panel, 50, 50);

        follower.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        ShouldBe(follower.Panel.PaintRect, new Rect(0, 0, 200, 200));
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task ViewSource_SourceIsFitted_BothShowTheFittedViewAfterResizeAndNewImageSize(bool sourceFirst) => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        PanelHost[] hosts = sourceFirst ? [source, follower] : [follower, source];

        foreach (PanelHost host in hosts) { host.Resize(400, 400); }

        source.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        foreach (PanelHost host in hosts)
        {
            host.Panel.Zoom.Should().Be(4);
            ShouldBe(host.Panel.PaintRect, new Rect(0, 100, 400, 200));
        }

        foreach (PanelHost host in hosts) { SetGreyImage(host.Panel, 400, 200); }

        source.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        foreach (PanelHost host in hosts)
        {
            host.Panel.Zoom.Should().Be(1);
            ShouldBe(host.Panel.PaintRect, new Rect(0, 100, 400, 200));
        }
    });


    [TestMethod]
    public Task ViewSource_AlreadyMatching_KeepsTheCentredMode() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;

        follower.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        ShouldMatch(follower, source);
    });


    /// <summary>
    /// Following in a loop is not supported, but it must not hang or overflow the stack.
    /// </summary>
    [TestMethod]
    public Task ViewSource_PanelsFollowingEachOther_FinishesWithoutLooping() => OnTwoPanels((first, second) =>
    {
        first.Panel.ViewSource = second.Panel;
        second.Panel.ViewSource = first.Panel;
        int changes = 0;
        first.Panel.PaintRectChanged += (_, _) => changes++;
        second.Panel.PaintRectChanged += (_, _) => changes++;

        Wheel(first, 1);
        changes.Should().Be(2, "each panel changes once");

        DragBy(second, new Vector(10, 10));
        changes.Should().Be(4, "each panel changes once more");
    });


    [TestMethod]
    public Task ViewSource_FollowerDetachedAndReattached_MatchesAgain() => OnTwoPanels((source, follower) =>
    {
        follower.Panel.ViewSource = source.Panel;
        Rect before = follower.Panel.PaintRect;

        follower.Window.Content = null;
        follower.Settle();
        Wheel(source, 1);
        follower.Panel.PaintRect.Should().Be(before, "a detached panel must not be reachable from its source");

        follower.Window.Content = follower.Panel;
        follower.Settle();
        ShouldMatch(follower, source);

        Wheel(source, 1);
        ShouldMatch(follower, source);
    });


    [TestMethod]
    public Task ViewSource_ClosedFollower_CanBeCollected() => HeadlessTestSession.RunAsync(() =>
    {
        using var source = new PanelHost(200, 200, 1);
        SetGreyImage(source.Panel, 100, 50);

        WeakReference follower = FollowThenClose(source.Panel);

        // Drops what Avalonia itself still holds from the closed window.
        Wheel(source, 1);
        source.Settle();
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            source.Settle();
        }

        follower.IsAlive.Should().BeFalse();
        return Task.CompletedTask;
    });


    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference FollowThenClose(BitmapDisplayPanel source)
    {
        using var host = new PanelHost(200, 200, 1);
        SetGreyImage(host.Panel, 100, 50);
        host.Panel.ViewSource = source;
        return new WeakReference(host.Panel);
    }


    /// <summary>Runs a test with a 100×50 image in a 200×200 panel, which fits it at zoom 2 × scale.</summary>
    private static Task OnPanel(double scale, Action<PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using PanelHost host = ShowPanel(scale);
        test(host);
        return Task.CompletedTask;
    });


    /// <summary>Runs a test with two panels set up as <see cref="OnPanel"/> does, in two windows.</summary>
    private static Task OnTwoPanels(Action<PanelHost, PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using PanelHost first = ShowPanel(1);
        using PanelHost second = ShowPanel(1);
        test(first, second);
        return Task.CompletedTask;
    });


    private static PanelHost ShowPanel(double scale)
    {
        var host = new PanelHost(200, 200, scale);
        SetGreyImage(host.Panel, 100, 50);
        host.Settle();
        return host;
    }


    private static void Wheel(PanelHost host, double notches) => Wheel(host, notches, s_pointer);


    private static void Wheel(PanelHost host, double notches, Point position) =>
        host.Window.MouseWheel(position, new Vector(0, notches));


    /// <summary>
    /// Raises a trackpad magnify event as Avalonia does on macOS, with the magnification in both
    /// parts of the delta. The headless platform cannot send one.
    /// </summary>
    /// <returns>Whether the event was handled.</returns>
    private static bool Pinch(PanelHost host, double magnification)
    {
        IPointer? pointer = null;
        void OnMoved(object? sender, PointerEventArgs e) => pointer = e.Pointer;
        host.Panel.PointerMoved += OnMoved;
        host.Window.MouseMove(s_pointer);
        host.Panel.PointerMoved -= OnMoved;

        var args = new PointerDeltaEventArgs(
            InputElement.PointerTouchPadGestureMagnifyEvent, host.Panel, pointer!, host.Panel, s_pointer, 0,
            new PointerPointProperties(), KeyModifiers.None, new Vector(magnification, magnification));
        host.Panel.RaiseEvent(args);
        return args.Handled;
    }


    /// <summary>Moves the pointer with the left button held.</summary>
    private static void Drag(PanelHost host, Point position) =>
        host.Window.MouseMove(position, RawInputModifiers.LeftMouseButton);


    private static void DragBy(PanelHost host, Vector distance)
    {
        host.Window.MouseDown(s_pointer, MouseButton.Left);
        Drag(host, s_pointer + distance);
        host.Window.MouseUp(s_pointer + distance, MouseButton.Left);
    }


    private static void SetGreyImage(BitmapDisplayPanel panel, int width, int height)
    {
        byte[] pixels = new byte[width * height];
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    private static void ShouldMatch(PanelHost follower, PanelHost source)
    {
        follower.Panel.Zoom.Should().Be(source.Panel.Zoom);
        follower.Panel.PaintRect.Should().Be(source.Panel.PaintRect);
    }


    private static void ShouldBe(Point actual, Point expected)
    {
        actual.X.Should().BeApproximately(expected.X, 0.001);
        actual.Y.Should().BeApproximately(expected.Y, 0.001);
    }


    private static void ShouldBe(Rect actual, Rect expected)
    {
        ShouldBe(actual.TopLeft, expected.TopLeft);
        ShouldBe(actual.BottomRight, expected.BottomRight);
    }
}

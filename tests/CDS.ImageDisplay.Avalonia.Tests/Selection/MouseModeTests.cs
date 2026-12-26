using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Selection;
using CDS.ImageDisplay.Tests.Display;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;

namespace CDS.ImageDisplay.Tests.Selection;

/// <summary>
/// Tests for who gets the left button, the pointer events in image coordinates, the spacebar and the
/// keyboard focus of a <see cref="BitmapDisplayPanel"/>.
/// </summary>
[TestClass]
[TestCategory("BitmapDisplayPanel")]
public sealed class MouseModeTests
{
    private static readonly Point s_start = new(60, 80);
    private static readonly Vector s_distance = new(30, -20);


    [TestMethod]
    public Task MouseMode_DefaultsToNone() => OnPanel(ImageMouseMode.None, host =>
        new BitmapDisplayPanel().MouseMode.Should().Be(ImageMouseMode.None));


    [TestMethod]
    public Task MouseMode_Undefined_Throws() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Action set = () => host.Panel.MouseMode = (ImageMouseMode)99;

        set.Should().Throw<ArgumentException>();
        host.Panel.MouseMode.Should().Be(ImageMouseMode.Custom);
    });


    [TestMethod]
    public Task Custom_LeftDrag_BelongsToTheApp() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<string> log = Record(host.Panel);

        DragBy(host, s_distance);

        host.Panel.PaintRect.Should().Be(before);
        log.Should().Equal("Pressed Left", "Moved None", "Moved None", "Released Left", "CaptureLost");
    });


    [TestMethod]
    public Task Custom_DragBeyondThePanel_KeepsReporting() => HeadlessTestSession.RunAsync(() =>
    {
        // The panel is narrower than its window, so that only the capture can bring it these moves.
        using var host = new PanelHost(new BitmapDisplayPanel { Width = 200, Height = 200 }, 400, 200, 1);
        host.Panel.MouseMode = ImageMouseMode.Custom;
        SetImage(host.Panel, 100, 100);
        host.Settle();
        ImagePointerEventArgs? last = null;
        host.Panel.ImagePointerMoved += (_, e) => last = e;

        // The panel is centred, from 100 to 300 across.
        host.Window.MouseDown(new Point(160, 80), MouseButton.Left);
        Drag(host, new Point(50, 100));

        last.Should().NotBeNull();
        last!.IsOverImage.Should().BeFalse();
        last.PointerEvent.GetPosition(host.Panel).Should().Be(new Point(-50, 100));
        last.ImagePosition.X.Should().BeApproximately(-25, 0.01f);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task Custom_AnotherButtonDuringTheDrag_IsReportedAsItself() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<string> log = Record(host.Panel);

        host.Window.MouseDown(s_start, MouseButton.Left);
        host.Window.MouseDown(s_start, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        host.Window.MouseUp(s_start, MouseButton.Right, RawInputModifiers.LeftMouseButton);
        host.Window.MouseUp(s_start, MouseButton.Left);

        log.Should().Equal("Pressed Left", "Pressed Right", "Released Right", "Released Left", "CaptureLost");
        host.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    public Task Custom_LeftDragWhileRightIsHeld_BelongsToTheApp() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<string> log = Record(host.Panel);

        host.Window.MouseDown(s_start, MouseButton.Right);
        host.Window.MouseDown(s_start, MouseButton.Left, RawInputModifiers.RightMouseButton);
        host.Window.MouseUp(s_start, MouseButton.Left, RawInputModifiers.RightMouseButton);
        host.Window.MouseUp(s_start, MouseButton.Right);

        log.Should().Equal("Pressed Right", "Pressed Left", "Released Left", "Released Right", "CaptureLost");
        host.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    public Task Custom_ReleaseWasLost_IsReportedAtTheNextMove() => OnPanel(ImageMouseMode.Custom, host =>
    {
        List<string> log = Record(host.Panel);

        host.Window.MouseDown(s_start, MouseButton.Left);
        host.Window.MouseMove(s_start + s_distance);
        host.Window.MouseMove(s_start);

        log.Should().Equal("Pressed Left", "Released Left", "CaptureLost", "Moved None", "Moved None");
    });


    [TestMethod]
    public Task Custom_ReleaseWasLost_IsReportedAtTheNextPress() => OnPanel(ImageMouseMode.Custom, host =>
    {
        List<string> log = Record(host.Panel);

        host.Window.MouseDown(s_start, MouseButton.Left);
        host.Window.MouseDown(s_start, MouseButton.Left);
        host.Window.MouseUp(s_start, MouseButton.Left);

        log.Where(entry => entry != "CaptureLost").Should().Equal(
            "Pressed Left", "Released Left", "Pressed Left", "Released Left");
    });


    [TestMethod]
    public Task LeavingCustomDuringADrag_GivesTheButtonBack() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<string> log = Record(host.Panel);
        host.Window.MouseDown(s_start, MouseButton.Left);

        host.Panel.MouseMode = ImageMouseMode.None;

        log.Should().Equal("Pressed Left", "CaptureLost");
        Drag(host, s_start + s_distance);
        host.Window.MouseUp(s_start + s_distance, MouseButton.Left);
        host.Panel.PaintRect.Should().Be(before, "the interrupted drag must not turn into a pan");

        DragBy(host, s_distance);
        ShouldBe(host.Panel.PaintRect, before.Translate(s_distance));
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task Events_CarryImagePositions(double scale) => OnPanel(ImageMouseMode.Custom, host =>
    {
        List<ImagePointerEventArgs> events = Collect(host.Panel);
        var pointer = new Point(61, 81);

        host.Window.MouseDown(pointer, MouseButton.Left);
        Drag(host, pointer);
        host.Window.MouseUp(pointer, MouseButton.Left);

        events.Should().HaveCount(3);
        foreach (ImagePointerEventArgs e in events)
        {
            e.ImagePosition.X.Should().BeApproximately(30.5f, 0.01f);
            e.ImagePosition.Y.Should().BeApproximately(40.5f, 0.01f);
            e.Pixel.Should().Be(new System.Drawing.Point(30, 40));
            e.IsOverImage.Should().BeTrue();
        }
    }, scale);


    [TestMethod]
    public Task Events_WithAMappingScaleFactor_StillKnowTheImage() => OnPanel(ImageMouseMode.Custom, host =>
    {
        host.Panel.MapImageToDisplayScaleFactor = 0.5f;
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        host.Window.MouseMove(new Point(180, 180));

        events.Should().ContainSingle();
        events[0].ImagePosition.X.Should().BeApproximately(180, 0.01f);
        events[0].IsOverImage.Should().BeTrue();
    });


    [TestMethod]
    public Task Events_BesideTheImage() => OnPanel(ImageMouseMode.Custom, host =>
    {
        SetImage(host.Panel, 4, 80);
        host.Settle();
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        host.Window.MouseMove(new Point(1, 1));

        events.Should().ContainSingle();
        events[0].IsOverImage.Should().BeFalse();
        events[0].Pixel.X.Should().BeNegative();
    });


    [TestMethod]
    public Task Events_NoImage_AreStillRaised() => OnPanel(ImageMouseMode.Custom, host =>
    {
        host.Panel.ClearImage();
        host.Settle();
        List<string> log = Record(host.Panel);
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        DragBy(host, s_distance);

        log.Should().Equal("Pressed Left", "Moved None", "Moved None", "Released Left", "CaptureLost");
        events.Should().OnlyContain(e => !e.IsOverImage);
    });


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task Events_InNoneMode_AreRaised_AndTheDragPans(bool lockedDuringTheDrag) => OnPanel(ImageMouseMode.None, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<string> log = Record(host.Panel);

        host.Window.MouseMove(s_start);
        host.Window.MouseDown(s_start, MouseButton.Left);
        Drag(host, s_start + s_distance);
        ShouldBe(host.Panel.PaintRect, before.Translate(s_distance));

        host.Panel.IsViewLocked = lockedDuringTheDrag;
        Drag(host, s_start + s_distance);
        host.Window.MouseUp(s_start + s_distance, MouseButton.Left);
        host.Window.MouseMove(s_start);

        log.Where(entry => entry != "CaptureLost").Should().Equal(
            "Moved None", "Pressed Left panning", "Moved None panning", "Moved None panning", "Released Left panning", "Moved None");
    });


    [TestMethod]
    public Task Space_MakesACustomDragPan() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        SpaceDown(host);
        DragBy(host, s_distance);
        SpaceUp(host);

        ShouldBe(host.Panel.PaintRect, before.Translate(s_distance));
        events.Should().HaveCount(4).And.OnlyContain(e => e.IsPanning);

        events.Clear();
        Rect panned = host.Panel.PaintRect;
        DragBy(host, s_distance);
        host.Panel.PaintRect.Should().Be(panned, "the spacebar is up again");
        events.Should().HaveCount(4).And.OnlyContain(e => !e.IsPanning);
    });


    [TestMethod]
    public Task Space_LockedView_DoesNothing() => OnPanel(ImageMouseMode.Custom, host =>
    {
        host.Panel.IsViewLocked = true;
        Rect before = host.Panel.PaintRect;
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        SpaceDown(host);
        DragBy(host, s_distance);

        host.Panel.PaintRect.Should().Be(before);
        events.Should().HaveCount(4).And.OnlyContain(e => e.IsPanning);
    });


    [TestMethod]
    public Task Space_ReleasedDuringTheDrag_KeepsPanning() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        SpaceDown(host);
        host.Window.MouseDown(s_start, MouseButton.Left);
        SpaceUp(host);
        Drag(host, s_start + s_distance);
        host.Window.MouseUp(s_start + s_distance, MouseButton.Left);

        ShouldBe(host.Panel.PaintRect, before.Translate(s_distance));
        events.Should().HaveCount(3).And.OnlyContain(e => e.IsPanning);
    });


    [TestMethod]
    public Task Space_PressedDuringTheDrag_ChangesNothing() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        host.Window.MouseDown(s_start, MouseButton.Left);
        SpaceDown(host);
        Drag(host, s_start + s_distance);
        host.Window.MouseUp(s_start + s_distance, MouseButton.Left);

        host.Panel.PaintRect.Should().Be(before);
        events.Should().HaveCount(3).And.OnlyContain(e => !e.IsPanning);
    });


    [TestMethod]
    [DataRow(typeof(Button))]
    [DataRow(typeof(ToggleButton))]
    [DataRow(typeof(TextBox))]
    public Task Space_WithFocusOnAButton_PansAndDoesNotClickIt(Type type) => BesideAControl(type, (host, other) =>
    {
        int clicks = 0;
        if (other is Button button) { button.Click += (_, _) => clicks++; }
        host.Panel.MouseMode = ImageMouseMode.Custom;
        Rect before = host.Panel.PaintRect;

        SpaceDown(host);
        DragBy(host, s_distance);
        SpaceUp(host);

        ShouldBe(host.Panel.PaintRect, before.Translate(s_distance));
        clicks.Should().Be(0);
        host.Panel.IsFocused.Should().BeTrue();
    });


    [TestMethod]
    [DataRow(RawInputModifiers.Shift, true)]
    [DataRow(RawInputModifiers.Alt, false)]
    [DataRow(RawInputModifiers.Control, false)]
    [DataRow(RawInputModifiers.Meta, false)]
    public Task Space_WithAModifier_PansOnlyWithShift(RawInputModifiers modifiers, bool pans) => OnPanel(ImageMouseMode.Custom, host =>
    {
        host.Panel.Focus().Should().BeTrue();
        bool? handled = null;
        host.Window.AddHandler(InputElement.KeyDownEvent, (_, e) => handled = e.Handled, RoutingStrategies.Bubble, handledEventsToo: true);
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        SpaceDown(host, modifiers);
        DragBy(host, s_distance);

        events.Should().HaveCount(4).And.OnlyContain(e => e.IsPanning == pans);
        handled.Should().Be(pans, "the key is used only for panning");
    });


    [TestMethod]
    public Task Space_ReleasedWithAModifier_StopsPanning() => OnPanel(ImageMouseMode.Custom, host =>
    {
        SpaceDown(host);
        SpaceUp(host, RawInputModifiers.Alt);
        List<ImagePointerEventArgs> events = Collect(host.Panel);

        DragBy(host, s_distance);

        events.Should().HaveCount(4).And.OnlyContain(e => !e.IsPanning);
    });


    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public Task PanelRemovedDuringAPan_RaisesNoReleaseWhenItIsBack(bool locked) => OnPanel(ImageMouseMode.None, host =>
    {
        host.Panel.IsViewLocked = locked;
        host.Window.MouseDown(s_start, MouseButton.Left);
        host.Window.Content = null;
        host.Settle();
        host.Window.MouseUp(s_start, MouseButton.Left);
        host.Window.Content = host.Panel;
        host.Settle();
        List<string> log = Record(host.Panel);

        host.Window.MouseMove(s_start);

        log.Should().Equal("Moved None");
    });


    [TestMethod]
    public Task Space_WindowDeactivated_IsForgotten() => OnPanel(ImageMouseMode.Custom, host =>
    {
        Rect before = host.Panel.PaintRect;
        SpaceDown(host);

        // The key's release then goes to another window. The headless platform cannot deactivate one.
        RaiseDeactivated(host.Window);
        List<ImagePointerEventArgs> events = Collect(host.Panel);
        DragBy(host, s_distance);

        host.Panel.PaintRect.Should().Be(before);
        events.Should().HaveCount(4).And.OnlyContain(e => !e.IsPanning);
    });


    [TestMethod]
    public Task Space_PanelRemovedFromItsWindow_IsForgotten() => OnPanel(ImageMouseMode.Custom, host =>
    {
        SpaceDown(host);
        host.Window.Content = null;
        host.Settle();
        SpaceUp(host);
        host.Window.Content = host.Panel;
        host.Settle();
        Rect before = host.Panel.PaintRect;

        DragBy(host, s_distance);

        host.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    [DataRow(ImageMouseMode.None, false)]
    [DataRow(ImageMouseMode.Region, true)]
    [DataRow(ImageMouseMode.Custom, true)]
    public Task Space_WithFocusOnThePanel_IsHandledUnlessTheModeIsNone(ImageMouseMode mode, bool expected) => OnPanel(mode, host =>
    {
        host.Panel.Focusable = true;
        host.Panel.Focus().Should().BeTrue();
        bool? handled = null;
        host.Window.AddHandler(InputElement.KeyDownEvent, (_, e) => handled = e.Handled, RoutingStrategies.Bubble, handledEventsToo: true);

        SpaceDown(host);

        handled.Should().Be(expected);
    });


    [TestMethod]
    public Task Focus_NoneMode_ClickLeavesItAlone() => BesideAControl(typeof(TextBox), (host, textBox) =>
    {
        Click(host, MouseButton.Left);

        textBox.IsFocused.Should().BeTrue();
    });


    [TestMethod]
    [DataRow(ImageMouseMode.Region)]
    [DataRow(ImageMouseMode.Line)]
    [DataRow(ImageMouseMode.Points)]
    [DataRow(ImageMouseMode.Custom)]
    public Task Focus_OtherModes_OnlyALeftPressTakesIt(ImageMouseMode mode) => BesideAControl(typeof(TextBox), (host, textBox) =>
    {
        host.Panel.MouseMode = mode;
        textBox.IsFocused.Should().BeTrue("the mode changed");

        host.Window.MouseMove(s_start);
        textBox.IsFocused.Should().BeTrue("the pointer moved over the panel");

        host.Window.MouseWheel(s_start, new Vector(0, 1));
        textBox.IsFocused.Should().BeTrue("the wheel turned");

        Click(host, MouseButton.Right);
        textBox.IsFocused.Should().BeTrue("the right button was clicked");

        SetImage(host.Panel, 50, 50);
        host.Settle();
        textBox.IsFocused.Should().BeTrue("a new image arrived");

        host.Window.MouseDown(s_start, MouseButton.Left);
        textBox.IsFocused.Should().BeFalse();
        host.Panel.IsFocused.Should().BeTrue();
    });


    [TestMethod]
    public Task Focusable_FollowsTheMode() => OnPanel(ImageMouseMode.None, host =>
    {
        host.Panel.Focusable.Should().BeFalse();

        host.Panel.MouseMode = ImageMouseMode.Custom;
        host.Panel.Focusable.Should().BeTrue();

        host.Panel.MouseMode = ImageMouseMode.Region;
        host.Panel.Focusable.Should().BeTrue("the mode changed from one that can take the focus to another");

        host.Panel.MouseMode = ImageMouseMode.None;
        host.Panel.Focusable.Should().BeFalse();
    });


    [TestMethod]
    [DataRow(ImageMouseMode.None, true)]
    [DataRow(ImageMouseMode.Custom, false)]
    public Task Focusable_SetByTheAppAfterTheMode_IsRespected(ImageMouseMode mode, bool value) => OnPanel(mode, host =>
    {
        host.Panel.Focusable = value;

        host.Panel.Focusable.Should().Be(value);
    });


    [TestMethod]
    [DataRow(ImageMouseMode.None, true, false)]
    [DataRow(ImageMouseMode.Custom, false, false)]
    [DataRow(ImageMouseMode.Custom, false, true)]
    public Task Focusable_SetByTheApp_IsRespected(ImageMouseMode mode, bool value, bool fromStyle) => HeadlessTestSession.RunAsync(() =>
    {
        var panel = new BitmapDisplayPanel();

        if (fromStyle)
        {
            panel.Styles.Add(new Style(x => x.OfType<BitmapDisplayPanel>())
            {
                Setters = { new Setter(InputElement.FocusableProperty, value) },
            });
        }
        else
        {
            panel.Focusable = value;
        }

        using var host = new PanelHost(panel, 200, 200, 1);

        // Both ways round, so that the value also survives a change of mode.
        panel.MouseMode = mode == ImageMouseMode.None ? ImageMouseMode.Custom : ImageMouseMode.None;
        panel.Focusable.Should().Be(value);
        panel.MouseMode = mode;
        panel.Focusable.Should().Be(value);
        return Task.CompletedTask;
    });


    [TestMethod]
    [DataRow(ImageMouseMode.None, true, false)]
    [DataRow(ImageMouseMode.None, true, true)]
    [DataRow(ImageMouseMode.Region, false, false)]
    [DataRow(ImageMouseMode.Region, false, true)]
    [DataRow(ImageMouseMode.Region, true, false)]
    public Task Focusable_AppsValueRemoved_FollowsTheModeAgain(ImageMouseMode mode, bool value, bool fromStyle) => OnPanel(mode, host =>
    {
        BitmapDisplayPanel panel = host.Panel;

        if (fromStyle)
        {
            panel.Styles.Add(new Style(x => x.OfType<BitmapDisplayPanel>().Class("special"))
            {
                Setters = { new Setter(InputElement.FocusableProperty, value) },
            });
            panel.Classes.Add("special");
        }
        else
        {
            panel.Focusable = value;
        }

        host.Settle();
        panel.Focusable.Should().Be(value);

        if (fromStyle) { panel.Classes.Remove("special"); } else { panel.ClearValue(InputElement.FocusableProperty); }

        host.Settle();
        panel.Focusable.Should().Be(mode != ImageMouseMode.None);
    });


    [TestMethod]
    public Task ViewLockedDuringACustomDrag_DoesNotEndIt() => OnPanel(ImageMouseMode.Custom, host =>
    {
        List<string> log = Record(host.Panel);
        host.Window.MouseDown(s_start, MouseButton.Left);

        host.Panel.IsViewLocked = true;
        Drag(host, s_start + s_distance);
        host.Window.MouseUp(s_start + s_distance, MouseButton.Left);

        log.Should().Equal("Pressed Left", "Moved None", "Released Left", "CaptureLost");
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task ClosedPanel_CanBeCollected(bool closeWindow) => HeadlessTestSession.RunAsync(() =>
    {
        // The window outlives the panel, so its key handlers would keep the panel alive.
        using var other = new PanelHost(200, 200, 1);
        var window = new Window { Width = 200, Height = 200 };
        window.Show();
        WeakReference panel = UseThenRemove(window, closeWindow);

        // Drops what Avalonia itself still holds from the removed panel.
        other.Window.MouseMove(s_start);
        other.Settle();
        for (int i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            other.Settle();
        }

        panel.IsAlive.Should().BeFalse();
        GC.KeepAlive(window);
        if (!closeWindow) { window.Close(); }
        return Task.CompletedTask;
    });


    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference UseThenRemove(Window window, bool closeWindow)
    {
        var panel = new BitmapDisplayPanel { MouseMode = ImageMouseMode.Custom };
        window.Content = panel;
        Dispatcher.UIThread.RunJobs();
        SetImage(panel, 100, 100);
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");

        if (closeWindow) { window.Close(); }
        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        return new WeakReference(panel);
    }


    /// <summary>Runs a test with a 100×100 image filling a 200×200 panel.</summary>
    private static Task OnPanel(ImageMouseMode mode, Action<PanelHost> test, double scale = 1) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(200, 200, scale);
        host.Panel.MouseMode = mode;
        SetImage(host.Panel, 100, 100);
        host.Settle();
        test(host);
        return Task.CompletedTask;
    });


    /// <summary>
    /// Runs a test as <see cref="OnPanel"/> does, in <see cref="ImageMouseMode.None"/>, with another
    /// control to the right of the panel. That control has the keyboard focus.
    /// </summary>
    private static Task BesideAControl(Type otherType, Action<PanelHost, Control> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(300, 200, 1);
        var other = (Control)Activator.CreateInstance(otherType)!;
        host.Window.Content = null;
        host.Panel.Width = 200;
        host.Window.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { host.Panel, other } };
        SetImage(host.Panel, 100, 100);
        host.Settle();
        other.Focus().Should().BeTrue();
        test(host, other);
        return Task.CompletedTask;
    });


    /// <summary>Lists the pointer events and the loss of the capture, in the order they are raised.</summary>
    private static List<string> Record(BitmapDisplayPanel panel)
    {
        var log = new List<string>();
        void Add(string name, ImagePointerEventArgs e) => log.Add($"{name} {e.Button}{(e.IsPanning ? " panning" : "")}");
        panel.ImagePointerPressed += (_, e) => Add("Pressed", e);
        panel.ImagePointerMoved += (_, e) => Add("Moved", e);
        panel.ImagePointerReleased += (_, e) => Add("Released", e);
        panel.PointerCaptureLost += (_, _) => log.Add("CaptureLost");
        return log;
    }


    private static List<ImagePointerEventArgs> Collect(BitmapDisplayPanel panel)
    {
        var events = new List<ImagePointerEventArgs>();
        panel.ImagePointerPressed += (_, e) => events.Add(e);
        panel.ImagePointerMoved += (_, e) => events.Add(e);
        panel.ImagePointerReleased += (_, e) => events.Add(e);
        return events;
    }


    /// <summary>Moves the pointer with the left button held.</summary>
    private static void Drag(PanelHost host, Point position) =>
        host.Window.MouseMove(position, RawInputModifiers.LeftMouseButton);


    /// <summary>Presses at <see cref="s_start"/>, moves in two steps and releases.</summary>
    private static void DragBy(PanelHost host, Vector distance)
    {
        host.Window.MouseDown(s_start, MouseButton.Left);
        Drag(host, s_start + (distance / 2));
        Drag(host, s_start + distance);
        host.Window.MouseUp(s_start + distance, MouseButton.Left);
    }


    private static void Click(PanelHost host, MouseButton button)
    {
        host.Window.MouseDown(s_start, button);
        host.Window.MouseUp(s_start, button);
    }


    private static void SpaceDown(PanelHost host, RawInputModifiers modifiers = RawInputModifiers.None) =>
        host.Window.KeyPress(Key.Space, modifiers, PhysicalKey.Space, " ");


    private static void SpaceUp(PanelHost host, RawInputModifiers modifiers = RawInputModifiers.None) =>
        host.Window.KeyRelease(Key.Space, modifiers, PhysicalKey.Space, " ");


    /// <summary>Raises the window's event as the platform does, through its private handler.</summary>
    private static void RaiseDeactivated(Window window)
    {
        MethodInfo handler = typeof(WindowBase).GetMethod("HandleDeactivated", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Avalonia no longer has this method.");
        handler.Invoke(window, null);
    }


    private static void SetImage(BitmapDisplayPanel panel, int width, int height)
    {
        byte[] pixels = new byte[width * height];
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    private static void ShouldBe(Rect actual, Rect expected)
    {
        actual.X.Should().BeApproximately(expected.X, 0.001);
        actual.Y.Should().BeApproximately(expected.Y, 0.001);
        actual.Width.Should().BeApproximately(expected.Width, 0.001);
        actual.Height.Should().BeApproximately(expected.Height, 0.001);
    }
}

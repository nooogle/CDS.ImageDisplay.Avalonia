using System.ComponentModel;
using Avalonia;
using Avalonia.Data;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// Tests for the view of a <see cref="BitmapDisplayPanel"/>: fitting, zoom, display modes and
/// coordinate mapping.
/// </summary>
[TestClass]
[TestCategory("BitmapDisplayPanel")]
public sealed class BitmapDisplayPanelViewTests
{
    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task NewImage_ByDefault_IsFitted(double scale) => OnPanel(scale, host =>
    {
        ShouldBe(host.Panel.PaintRect, new Rect(0, 50, 200, 100));
        host.Panel.Zoom.Should().BeApproximately(2 * scale, 1e-6);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task ActualSize_AtScale_CoversOnePhysicalPixelPerImagePixel(double scale) => OnPanel(scale, host =>
    {
        host.Panel.DisplayMode = BitmapDisplayMode.ActualSizeCentred;

        host.Panel.Zoom.Should().Be(1);
        host.Panel.PaintRect.Width.Should().BeApproximately(100 / scale, 0.001);
    });


    [TestMethod]
    public Task Resize_WhileFitted_Refits() => OnPanel(1, host =>
    {
        host.Resize(400, 400);

        ShouldBe(host.Panel.PaintRect, new Rect(0, 100, 400, 200));
    });


    [TestMethod]
    public Task ScaleChanged_WhileFitted_StaysFitted() => OnPanel(1, host =>
    {
        Rect before = host.Panel.PaintRect;
        host.Panel.Zoom.Should().Be(2);

        host.SetScale(2);

        ShouldBe(host.Panel.PaintRect, before);
        host.Panel.Zoom.Should().Be(4);
    });


    [TestMethod]
    public Task ScaleChanged_WhileFree_KeepsZoom() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;

        host.SetScale(2);

        host.Panel.Zoom.Should().Be(3);
        ShouldBe(host.Panel.PaintRect, new Rect(25, 62.5, 150, 75));
    });


    [TestMethod]
    public Task ZoomSetInCode_WhileFitted_SwitchesToFree() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
        host.Panel.Zoom.Should().Be(3);
        ShouldBe(host.Panel.PaintRect, new Rect(-50, 25, 300, 150));
    });


    [TestMethod]
    public Task SameSizeImage_AfterZoom_KeepsTheView() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;
        Rect before = host.Panel.PaintRect;

        SetGreyImage(host.Panel, 100, 50);
        host.Settle();

        host.Panel.PaintRect.Should().Be(before);
    });


    [TestMethod]
    public Task DifferentSizeImage_AfterZoomFromFit_Refits() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;

        SetGreyImage(host.Panel, 50, 50);

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        ShouldBe(host.Panel.PaintRect, new Rect(0, 0, 200, 200));
        host.Panel.Zoom.Should().Be(4);
    });


    [TestMethod]
    public Task DifferentSizeImage_AfterZoomFromActualSize_ReturnsToActualSize() => OnPanel(1, host =>
    {
        host.Panel.DisplayMode = BitmapDisplayMode.ActualSizeCentred;
        host.Panel.Zoom = 3;

        SetGreyImage(host.Panel, 50, 50);

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.ActualSizeCentred);
        host.Panel.Zoom.Should().Be(1);
    });


    [TestMethod]
    public Task DifferentSizeImage_WhenAppChoseFree_KeepsZoom() => OnPanel(1, host =>
    {
        host.Panel.DisplayMode = BitmapDisplayMode.Free;
        host.Panel.Zoom = 3;

        SetGreyImage(host.Panel, 50, 50);

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
        host.Panel.Zoom.Should().Be(3);
    });


    [TestMethod]
    public Task DifferentSizeImage_WhenAppChoseFreeAfterZoom_KeepsZoom() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;
        host.Panel.DisplayMode = BitmapDisplayMode.Free;

        SetGreyImage(host.Panel, 50, 50);

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
        host.Panel.Zoom.Should().Be(3);
    });


    [TestMethod]
    public Task SettingFitMode_AfterZoom_RestoresTheFit() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;

        host.Panel.DisplayMode = BitmapDisplayMode.FitToWindowCentred;

        ShouldBe(host.Panel.PaintRect, new Rect(0, 50, 200, 100));
        host.Panel.Zoom.Should().Be(2);
    });


    [TestMethod]
    [DataRow(500.0, 200.0)]
    [DataRow(0.0001, 0.01)]
    public Task Zoom_BeyondLimits_IsClamped(double zoom, double expected) => OnPanel(1, host =>
    {
        host.Panel.Zoom = zoom;

        host.Panel.Zoom.Should().BeApproximately(expected, 1e-6);
        host.Panel.PaintRect.Width.Should().BeApproximately(100 * expected, 0.001);
    });


    [TestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public Task Zoom_NotFinite_Throws(double zoom) => OnPanel(1, host =>
    {
        Action act = () => host.Panel.Zoom = zoom;

        act.Should().Throw<ArgumentException>();
        host.Panel.Zoom.Should().Be(2);
    });


    [TestMethod]
    public Task Zoom_Rejected_KeepsTheFit() => OnPanel(1, host =>
    {
        Action act = () => host.Panel.Zoom = double.NaN;
        act.Should().Throw<ArgumentException>();

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        host.Resize(400, 400);
        host.Panel.Zoom.Should().Be(4);
    });


    [TestMethod]
    public Task ZoomSetInCode_ToTheFittedZoom_SwitchesToFree() => OnPanel(1, host =>
    {
        host.Panel.Zoom = host.Panel.Zoom;

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
        host.Resize(400, 400);
        host.Panel.Zoom.Should().Be(2);
        ShouldBe(host.Panel.PaintRect, new Rect(100, 150, 200, 100));

        SetGreyImage(host.Panel, 50, 50);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred, "the centred mode is remembered");
    });


    [TestMethod]
    public Task ZoomOf1_SetBeforeTheFirstImage_IsKept() => HeadlessTestSession.RunAsync(() =>
    {
        var panel = new BitmapDisplayPanel { Zoom = 1 };
        SetGreyImage(panel, 400, 200);

        using var host = new PanelHost(panel, 200, 200, 1);

        panel.Zoom.Should().Be(1);
        panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
        ShouldBe(panel.PaintRect, new Rect(-100, 0, 400, 200));
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task ZoomSetInCode_WhenAHandlerRestoresTheFit_StaysFitted() => OnPanel(1, host =>
    {
        host.Panel.PaintRectChanged += (_, _) => host.Panel.DisplayMode = BitmapDisplayMode.FitToWindowCentred;

        host.Panel.Zoom = 3;

        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        host.Panel.Zoom.Should().Be(2);
    });


    [TestMethod]
    public Task DisplayMode_Invalid_ThrowsAndKeepsTheRememberedMode() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;

        Action act = () => host.Panel.DisplayMode = (BitmapDisplayMode)99;
        act.Should().Throw<ArgumentException>();
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);

        SetGreyImage(host.Panel, 50, 50);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
    });


    [TestMethod]
    public Task Zoom_WithinToleranceOf1_SnapsTo1() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 1.005;

        host.Panel.Zoom.Should().Be(1);
        host.Panel.PaintRect.Width.Should().Be(100);
    });


    [TestMethod]
    public Task MapThereAndBack_AtScale2_ReturnsTheSamePoint() => OnPanel(2, host =>
    {
        var imagePoint = new PointF(12.5f, 7.25f);

        Point displayPoint = host.Panel.MapImageToDisplay(imagePoint, DisplayPixelAlign.TopLeft);
        PointF result = host.Panel.MapDisplayToImage(displayPoint);

        ShouldBe(displayPoint, new Point(25, 64.5));
        result.X.Should().BeApproximately(imagePoint.X, 0.001f);
        result.Y.Should().BeApproximately(imagePoint.Y, 0.001f);
    });


    [TestMethod]
    public Task MapRectangleThereAndBack_AtScale2_ReturnsTheSameRectangle() => OnPanel(2, host =>
    {
        var imageRect = new RectangleF(10, 20, 30, 5);

        Rect displayRect = host.Panel.MapImageToDisplay(imageRect, DisplayPixelAlign.TopLeft);
        RectangleF result = host.Panel.MapDisplayToImage(displayRect);

        ShouldBe(displayRect, new Rect(20, 90, 60, 10));
        result.X.Should().BeApproximately(imageRect.X, 0.001f);
        result.Y.Should().BeApproximately(imageRect.Y, 0.001f);
        result.Width.Should().BeApproximately(imageRect.Width, 0.001f);
        result.Height.Should().BeApproximately(imageRect.Height, 0.001f);
    });


    [TestMethod]
    public Task MapImageToDisplay_Distance_IsInDeviceIndependentUnits() => OnPanel(2, host =>
        host.Panel.MapImageToDisplay(10f).Should().BeApproximately(20, 0.001));


    [TestMethod]
    public Task MapImageToDisplay_Centre_IsHalfAPixelIn() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 4;
        var imagePoint = new PointF(10, 20);
        var imageRect = new RectangleF(10, 20, 5, 5);

        Point topLeft = host.Panel.MapImageToDisplay(imagePoint, DisplayPixelAlign.TopLeft);
        Point centre = host.Panel.MapImageToDisplay(imagePoint, DisplayPixelAlign.Centre);
        Rect centreRect = host.Panel.MapImageToDisplay(imageRect, DisplayPixelAlign.Centre);

        ShouldBe(centre, topLeft + new Vector(2, 2));
        ShouldBe(centreRect, new Rect(topLeft + new Vector(2, 2), new Avalonia.Size(20, 20)));
    });


    [TestMethod]
    public Task MapImageToDisplayScaleFactor_Half_HalvesMappedPositionsButNotTheImage() => OnPanel(1, host =>
    {
        host.Panel.MapImageToDisplayScaleFactor = 0.5f;

        ShouldBe(host.Panel.MapImageToDisplay(new PointF(100, 50), DisplayPixelAlign.TopLeft), new Point(100, 100));
        host.Panel.MapDisplayToImage(new Point(100, 100)).Should().Be(new PointF(100, 50));
        ShouldBe(host.Panel.PaintRect, new Rect(0, 50, 200, 100));
    });


    [TestMethod]
    [DataRow(BitmapDisplayMode.ActualSizeCentred, 1.0)]
    [DataRow(BitmapDisplayMode.FitToWindowCentred, 2.0)]
    public Task ModeSetBeforeTheImage_ZoomIsRightWhenTheImageArrives(BitmapDisplayMode mode, double expectedZoom) =>
        HeadlessTestSession.RunAsync(() =>
        {
            using var host = new PanelHost(200, 200, 1);
            host.Panel.Zoom = 3;
            host.Panel.DisplayMode = mode;

            SetGreyImage(host.Panel, 100, 50);

            host.Panel.DisplayMode.Should().Be(mode);
            host.Panel.Zoom.Should().Be(expectedZoom);
            host.Panel.PaintRect.Width.Should().BeApproximately(100 * expectedZoom, 0.001);
            return Task.CompletedTask;
        });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task ImageAndZoomSetBeforeShowing_AreKept(bool imageFirst) => HeadlessTestSession.RunAsync(() =>
    {
        var panel = new BitmapDisplayPanel();
        if (imageFirst) { SetGreyImage(panel, 100, 50); }
        panel.Zoom = 3;
        if (!imageFirst) { SetGreyImage(panel, 100, 50); }

        using var host = new PanelHost(panel, 200, 200, 1.5);

        panel.Zoom.Should().Be(3);
        panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
        ShouldBe(panel.PaintRect, new Rect(0, 50, 200, 100));
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task ImageSetBeforeShowing_IsFittedWhenShown() => HeadlessTestSession.RunAsync(() =>
    {
        var panel = new BitmapDisplayPanel();
        SetGreyImage(panel, 100, 50);
        panel.ImageSize.Should().Be(new Size(100, 50));

        using var host = new PanelHost(panel, 200, 200, 2);

        ShouldBe(panel.PaintRect, new Rect(0, 50, 200, 100));
        panel.Zoom.Should().Be(4);
        return Task.CompletedTask;
    });


    [TestMethod]
    public Task ClearImage_AfterZoom_EmptiesThePanelAndTheNextImageIsFitted() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;

        host.Panel.ClearImage();

        host.Panel.ImageSize.Should().Be(Size.Empty);
        host.Panel.PaintRect.Should().Be(default(Rect));
        host.Panel.TryGetPixel(0, 0, out _).Should().BeFalse();

        SetGreyImage(host.Panel, 100, 50);
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        ShouldBe(host.Panel.PaintRect, new Rect(0, 50, 200, 100));
    });


    [TestMethod]
    public Task Events_ReportEachChangeOnceWithThePropertiesUpToDate() => OnPanel(1, host =>
    {
        var events = new List<string>();
        host.Panel.ImageSizeChanged += (_, _) => events.Add($"size {host.Panel.ImageSize.Width}");
        host.Panel.PaintRectChanged += (_, _) =>
            events.Add($"rect {host.Panel.PaintRect.Width} zoom {host.Panel.Zoom} {host.Panel.DisplayMode}");

        host.Panel.Zoom = 3;
        SetGreyImage(host.Panel, 100, 50);
        SetGreyImage(host.Panel, 50, 50);
        host.Panel.ClearImage();

        events.Should().Equal(
            "rect 300 zoom 3 Free",
            "size 50",
            "rect 200 zoom 4 FitToWindowCentred",
            "size 0",
            "rect 0 zoom 4 FitToWindowCentred");
    });


    [TestMethod]
    public Task TwoWayBindings_SurviveChangesMadeByThePanel() => OnPanel(1, host =>
    {
        var model = new ViewModel();
        host.Panel.Bind(BitmapDisplayPanel.DisplayModeProperty, new Binding(nameof(model.Mode)) { Source = model });
        host.Panel.Bind(BitmapDisplayPanel.ZoomProperty, new Binding(nameof(model.Zoom)) { Source = model });

        model.Zoom = 3;
        host.Panel.Zoom.Should().Be(3);
        model.Mode.Should().Be(BitmapDisplayMode.Free, "the panel's own change of mode reaches the source");

        model.Mode = BitmapDisplayMode.FitToWindowCentred;
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        model.Zoom.Should().Be(2, "the fitted zoom reaches the source");

        model.Zoom = 4;
        SetGreyImage(host.Panel, 50, 50);
        model.Mode.Should().Be(BitmapDisplayMode.FitToWindowCentred);
        model.Zoom.Should().Be(4);

        model.Zoom = 5;
        host.Panel.Zoom.Should().Be(5, "the binding is still in place");
        host.Panel.DisplayMode.Should().Be(BitmapDisplayMode.Free);
    });


    [TestMethod]
    public Task CentreImage_InFreeMode_KeepsTheZoom() => OnPanel(1, host =>
    {
        host.Panel.Zoom = 3;
        host.Panel.CentreImage();

        host.Panel.Zoom.Should().Be(3);
        ShouldBe(host.Panel.PaintRect, new Rect(-50, 25, 300, 150));
    });


    [TestMethod]
    public Task TryGetPixel_ReturnsTheOriginalValue() => OnPanel(1, host =>
    {
        host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.Fire;

        host.Panel.TryGetPixel(99, 49, out PixelValue value).Should().BeTrue();
        value.Should().Be(new PixelValue(PixelFormat.Gray8, 128, 128, 128, 255));
        host.Panel.TryGetPixel(100, 49, out _).Should().BeFalse();
    });


    [TestMethod]
    public Task SetImage_InvalidSource_ThrowsAndKeepsTheImage() => OnPanel(1, host =>
    {
        using var source = new BufferImageSource(new byte[100], offset: 0, width: 10, height: 10, stride: 5, PixelFormat.Gray8);

        Action act = () => host.Panel.SetImage(source);

        act.Should().Throw<ArgumentException>();
        host.Panel.ImageSize.Should().Be(new Size(100, 50));
    });


    [TestMethod]
    public Task NonPropertyMembers_FromAnotherThread_Throw() => HeadlessTestSession.RunAsync(async () =>
    {
        var panel = new BitmapDisplayPanel();
        Action[] uses =
        [
            () => _ = panel.ImageSize,
            () => _ = panel.PaintRect,
            () => _ = panel.EffectiveGreyscalePalette,
            () => _ = panel.MapImageToDisplayScaleFactor,
            () => panel.MapImageToDisplayScaleFactor = 1,
            () => panel.MapImageToDisplay(default(PointF), DisplayPixelAlign.TopLeft),
            () => panel.MapImageToDisplay(default(RectangleF), DisplayPixelAlign.TopLeft),
            () => panel.MapImageToDisplay(1f),
            () => panel.MapDisplayToImage(default(Point)),
            () => panel.MapDisplayToImage(default(Rect)),
            () => panel.TryGetPixel(0, 0, out _),
            panel.CentreImage,
        ];

        foreach (Action use in uses)
        {
            Func<Task> act = () => Task.Run(use);
            await act.Should().ThrowAsync<InvalidOperationException>();
        }
    });


    /// <summary>Runs a test with a 100×50 mid-grey image in a 200×200 panel.</summary>
    private static Task OnPanel(double scale, Action<PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(200, 200, scale);
        SetGreyImage(host.Panel, 100, 50);
        host.Settle();
        test(host);
        return Task.CompletedTask;
    });


    private static void SetGreyImage(BitmapDisplayPanel panel, int width, int height)
    {
        byte[] pixels = new byte[width * height];
        Array.Fill(pixels, (byte)128);
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        panel.SetImage(source);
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


    private sealed class ViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public double Zoom
        {
            get;
            set { field = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Zoom))); }
        } = 1;

        public BitmapDisplayMode Mode
        {
            get;
            set { field = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Mode))); }
        }
    }
}

using System.Diagnostics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using AwesomeAssertions;
using CDS.ImageDisplay.Demo;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Selection;
using OpenCvSharp;
using Point = Avalonia.Point;
using Rect = Avalonia.Rect;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Tests.Demo;

/// <summary>
/// Tests that the demo app's window works.
/// </summary>
[TestClass]
[TestCategory("Demo")]
public sealed class DemoWindowTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);
    private static readonly Size s_testImageSize = new(4000, 3000);
    private static readonly Size s_liveSize = new(1280, 960);


    [TestMethod]
    public Task MainWindow_Opens_WithAnImageInBothPanels() => OnWindow(window =>
    {
        window.FindControl<BitmapDisplayPanel>("LeftPanel")!.ImageSize.IsEmpty.Should().BeFalse();
        window.FindControl<BitmapDisplayPanel>("RightPanel")!.ImageSize.IsEmpty.Should().BeFalse();
    });


    [TestMethod]
    public Task TestImage_AtActualSize_HasTheCheckerboardInTheMiddle() => OnWindow(window =>
    {
        window.LeftModeChoice.SelectedValue = BitmapDisplayMode.ActualSizeCentred;

        Point middle = CentreOf(window.LeftPanel, window.LeftPanel);
        System.Drawing.PointF position = window.LeftPanel.MapDisplayToImage(middle);
        window.LeftPanel.TryGetPixel((int)position.X, (int)position.Y, out PixelValue here);
        window.LeftPanel.TryGetPixel((int)position.X + 1, (int)position.Y, out PixelValue next);

        Math.Abs(here.Red - next.Red).Should().Be(255);
    });


    [TestMethod]
    public Task Choices_AreBoundToBothPanels() => OnWindow(window =>
    {
        window.PaletteChoice.SelectedValue = GreyscalePaletteMode.Viridis;
        window.SmoothSwitch.IsChecked = false;
        window.LockSwitch.IsChecked = true;

        foreach (BitmapDisplayPanel panel in new[] { window.LeftPanel, window.RightPanel })
        {
            panel.GreyscalePaletteMode.Should().Be(GreyscalePaletteMode.Viridis);
            panel.SmoothWhenReduced.Should().BeFalse();
            panel.IsViewLocked.Should().BeTrue();
        }
    });


    [TestMethod]
    public Task DisplayModeChoice_ShowsFree_AfterTheWheelIsUsed() => OnWindow(window =>
    {
        window.LeftModeChoice.SelectedValue.Should().Be(BitmapDisplayMode.FitToWindowCentred);

        window.MouseWheel(CentreOf(window.LeftPanel, window), new Vector(0, 1));

        window.LeftModeChoice.SelectedValue.Should().Be(BitmapDisplayMode.Free);
    });


    [TestMethod]
    public Task FollowSwitch_TurnsFollowingOnAndOff() => OnWindow(window =>
    {
        window.LeftPanel.Zoom = 2;
        window.RightPanel.Zoom.Should().Be(2);

        window.FollowSwitch.IsChecked = false;
        window.LeftPanel.Zoom = 3;
        window.RightPanel.Zoom.Should().Be(2);

        window.FollowSwitch.IsChecked = true;
        window.RightPanel.Zoom.Should().Be(3);
    });


    [TestMethod]
    public Task StatusLine_FollowsThePointerAndTheZoom() => OnWindow(window =>
    {
        window.MouseMove(CentreOf(window.LeftPanel, window));
        window.StatusText.Text.Should().StartWith("Original").And.Contain("X ").And.Contain("R ");
        string before = window.StatusText.Text!;

        // No pointer movement: the zoom alone must update it.
        window.LeftPanel.Zoom = 2;
        window.StatusText.Text.Should().NotBe(before).And.EndWith("Zoom 200%");

        window.MouseMove(CentreOf(window.RightPanel, window));
        window.StatusText.Text.Should().StartWith("Distance from edges").And.Contain("Grey ");

        window.MouseMove(new Point(1, 1));
        window.StatusText.Text.Should().StartWith("Move the pointer");
    });


    [TestMethod]
    public Task StatusLine_IsUpdatedWhileDragging() => OnWindow(window =>
    {
        window.LeftPanel.Zoom = 8;
        Point start = CentreOf(window.LeftPanel, window) + new Point(3, 3); // Well inside one image pixel.
        window.MouseMove(start);
        string before = window.StatusText.Text!;
        before.Should().Contain("X ");

        // A drag keeps the same image pixel under the pointer. The panel handles the moves, so a
        // status line that misses them reads the wrong pixel.
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(start + new Point(50, 30), RawInputModifiers.LeftMouseButton);

        window.StatusText.Text.Should().Be(before);
        window.MouseUp(start, MouseButton.Left);
    });


    [TestMethod]
    public Task Live_ShowsMovingFrames_AndStopsWhenSwitchedOff() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        LiveFeed feed = window.LiveFeed!;

        RunUntil(() => window.LeftPanel.ImageSize == s_liveSize && window.RightPanel.ImageSize == s_liveSize);
        PixelValue[] first = SampleRow(window.LeftPanel);
        RunUntil(() => !SampleRow(window.LeftPanel).SequenceEqual(first));

        window.LiveSwitch.IsChecked = false;

        feed.IsRunning.Should().BeFalse();
        window.LiveFeed.Should().BeNull();
    });


    [TestMethod]
    public Task Live_StopsWhenTheWindowCloses() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        LiveFeed feed = window.LiveFeed!;
        RunUntil(() => window.LeftPanel.ImageSize == s_liveSize);

        window.Close();

        feed.IsRunning.Should().BeFalse();
    });


    [TestMethod]
    public Task OpenFile_WhileLive_EndsLiveAndShowsTheFile() => OnWindow(async window =>
    {
        window.LiveSwitch.IsChecked = true;
        LiveFeed feed = window.LiveFeed!;
        using var image = new Mat(20, 30, MatType.CV_8UC1, new Scalar(77));
        Cv2.ImEncode(".png", image, out byte[] png);

        await window.OpenFileAsync("grey.png", () => Task.FromResult<Stream>(new MemoryStream(png)));
        Dispatcher.UIThread.RunJobs(); // A frame still waiting must not replace the file.

        feed.IsRunning.Should().BeFalse();
        window.LiveSwitch.IsChecked.Should().BeFalse();
        window.LeftPanel.ImageSize.Should().Be(new Size(30, 20));
        window.RightPanel.ImageSize.Should().Be(new Size(30, 20));
        window.LeftPanel.TryGetPixel(5, 5, out PixelValue value).Should().BeTrue();
        value.Should().Be(new PixelValue(PixelFormat.Gray8, 77, 77, 77, 255));
        window.PaletteHint.Text.Should().Contain("both panels");
    });


    [TestMethod]
    [DataRow(false, DisplayName = "Not an image")]
    [DataRow(true, DisplayName = "Cannot be opened")]
    public Task OpenFile_ThatFails_ShowsTheErrorAndKeepsTheImage(bool cannotOpen) => OnWindow(async window =>
    {
        await window.OpenFileAsync("bad.png", () => cannotOpen
            ? throw new UnauthorizedAccessException("no permission")
            : Task.FromResult<Stream>(new MemoryStream([1, 2, 3])));

        window.ErrorBar.IsVisible.Should().BeTrue();
        window.ErrorText.Text.Should().Contain("bad.png").And.Contain(cannotOpen ? "no permission" : "not an image");
        window.LeftPanel.ImageSize.Should().Be(s_testImageSize);
        window.OpenButton.IsEnabled.Should().BeTrue();
    });


    [TestMethod]
    public Task OpenFile_EightBitGrey_IsUntouched() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_8UC1, 10, 77, 200));

        ShouldShowGrey(window, 10, 77, 200);
        window.OriginalTitle.Text.Should().Contain("(8-bit grey)");
        window.PaletteHint.Text.Should().Contain("both panels");
        StatusOverLeftPanel(window).Should().Contain("Grey 77").And.NotContain("stretched");
    });


    [TestMethod]
    public Task OpenFile_EightBitColour_IsUntouched() => OnWindow(async window =>
    {
        using var image = new Mat(2, 3, MatType.CV_8UC3, new Scalar(10, 20, 200));

        await OpenTiffAsync(window, Encode(image));

        LeftPixel(window, 1).Should().Be(new PixelValue(PixelFormat.Bgr24, 10, 20, 200, 255));
        window.OriginalTitle.Text.Should().Contain("(8-bit colour)");
    });


    [TestMethod]
    public Task OpenFile_TwelveBitsInSixteen_AreStretched_AndTheUserIsTold() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_16UC1, 0, 1000, 4095));

        ShouldShowGrey(window, 0, 62, 255);
        window.OriginalTitle.Text.Should().Contain("16-bit grey, range 0 to 4095 shown as 0 to 255");
        StatusOverLeftPanel(window).Should().Contain("Grey 62 (stretched to 8 bits)");
    });


    [TestMethod]
    public Task OpenFile_Float_IsStretched() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_32FC1, 0, 0.25, 1));

        ShouldShowGrey(window, 0, 64, 255);
        window.OriginalTitle.Text.Should().Contain("32-bit float grey, range 0 to 1 shown as 0 to 255");
    });


    [TestMethod]
    [DataRow(double.NaN, 0)]
    [DataRow(double.PositiveInfinity, 255)]
    [DataRow(double.NegativeInfinity, 0)]
    public Task OpenFile_FloatThatIsNotFinite_DoesNotAffectTheRange(double odd, int shown) => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_32FC1, 2, odd, 3, 4));

        ShouldShowGrey(window, 0, shown, 128, 255);
        window.OriginalTitle.Text.Should().Contain("range 2 to 4");
    });


    [TestMethod]
    public Task OpenFile_FloatWithNoFiniteValue_IsBlack() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_32FC1, double.NaN, double.NaN));

        ShouldShowGrey(window, 0, 0);
        window.OriginalTitle.Text.Should().Contain("no finite values");
    });


    [TestMethod]
    public Task OpenFile_ConstantSixteenBit_IsMidGrey() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_16UC1, 1000, 1000, 1000));

        ShouldShowGrey(window, 128, 128, 128);
        window.OriginalTitle.Text.Should().Contain("every value 1000 shown as 128");
    });


    [TestMethod]
    public Task OpenFile_SixteenBitColour_UsesOneRangeForAllChannels() => OnWindow(async window =>
    {
        using var image = new Mat(2, 3, MatType.CV_16UC3, new Scalar(0, 1000, 4000));

        await OpenTiffAsync(window, Encode(image));

        LeftPixel(window, 1).Should().Be(new PixelValue(PixelFormat.Bgr24, 0, 64, 255, 255));
        window.OriginalTitle.Text.Should().Contain("16-bit colour, range 0 to 4000");
    });


    [TestMethod]
    public Task OpenFile_FloatWithAlpha_IgnoresTheAlpha() => OnWindow(async window =>
    {
        using var image = new Mat(2, 3, MatType.CV_32FC4, new Scalar(0, 1, 4, 100));

        await OpenTiffAsync(window, Encode(image));

        LeftPixel(window, 1).Should().Be(new PixelValue(PixelFormat.Bgr24, 0, 64, 255, 255));
    });


    [TestMethod]
    [DataRow(MatType.CV_64F, 1e9, 1e9 + 1, 1e9 + 4, "range 1000000000 to 1000000004", DisplayName = "64F")]
    [DataRow(MatType.CV_32S, 2000000000.0, 2000000001.0, 2000000004.0, "range 2000000000 to 2000000004", DisplayName = "32S")]
    [DataRow(MatType.CV_64F, 1e15, 1e15 + 1, 1e15 + 4, "range 1000000000000000 to 1000000000000004", DisplayName = "64F, larger")]
    [DataRow(MatType.CV_64F, 0.0, 0.25e300, 1e300, "range 0 to 1E+300", DisplayName = "64F, wide")]
    public Task OpenFile_ExtremeRange_IsStretched(int depth, double min, double quarter, double max, string range) =>
        OnWindow(async window =>
        {
            await OpenTiffAsync(window, Tiff(MatType.MakeType(depth, 1), min, quarter, max));

            ShouldShowGrey(window, 0, 64, 255);
            window.OriginalTitle.Text.Should().Contain(range);
        });


    [TestMethod]
    [DataRow(-1.7e308, 1.7e308, DisplayName = "Too wide")]
    [DataRow(0.0, 1e-310, DisplayName = "Too narrow")]
    public Task OpenFile_RangeThatOverflows_ShowsTheErrorAndKeepsTheImage(double min, double max) => OnWindow(async window =>
    {
        byte[] file = Tiff(MatType.CV_64FC1, min, max);

        await window.OpenFileAsync("extreme.tif", () => Task.FromResult<Stream>(new MemoryStream(file)));

        window.ErrorBar.IsVisible.Should().BeTrue();
        window.ErrorText.Text.Should().Contain("extreme.tif").And.Contain("cannot be stretched to 8 bits");
        window.LeftPanel.ImageSize.Should().Be(s_testImageSize);
    });


    [TestMethod]
    public Task StatusLine_OverTheRightPanel_SaysWhenItsInputWasStretched() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_16UC1, 0, 1000, 4095));
        StatusOver(window, window.RightPanel).Should().Contain("Grey ").And.Contain("(from an image stretched to 8 bits)");

        await OpenTiffAsync(window, Tiff(MatType.CV_8UC1, 10, 77, 200));
        StatusOver(window, window.RightPanel).Should().Contain("Grey ").And.NotContain("stretched");
    });


    [TestMethod]
    public void ImageFileType_ExcludesAvif_WhichNotEveryPlatformReads() =>
        MainWindow.ImageFileType.Patterns.Should().NotContain("*.avif");


    [TestMethod]
    public void ImageFileType_IncludesTiff()
    {
        MainWindow.ImageFileType.Patterns.Should().Contain(["*.tif", "*.tiff"]);
        MainWindow.ImageFileType.AppleUniformTypeIdentifiers.Should().Contain("public.tiff");
        MainWindow.ImageFileType.MimeTypes.Should().Contain("image/tiff");
    }


    [TestMethod]
    public Task FilterChoice_UpdatesAStill_AndKeepsTheView() => OnWindow(window =>
    {
        window.FollowSwitch.IsChecked = false;
        window.RightPanel.Zoom = 3;
        Rect view = window.RightPanel.PaintRect;
        LevelsInRow(window.RightPanel).Should().BeGreaterThan(2);

        window.FilterChoice.SelectedValue = ImageFilter.CannyEdges;

        LevelsInRow(window.RightPanel).Should().Be(2);
        window.PaletteHint.Text.Should().Contain("black or white");
        window.RightPanel.PaintRect.Should().Be(view);
        window.RightPanel.DisplayMode.Should().Be(BitmapDisplayMode.Free);

        window.FilterChoice.SelectedValue = ImageFilter.Grey;

        LevelsInRow(window.RightPanel).Should().BeGreaterThan(2);
        window.PaletteHint.Text.Should().NotContain("black or white");
        window.RightPanel.PaintRect.Should().Be(view);
    });


    [TestMethod]
    public Task FilterChoice_UpdatesALiveFeed_ThenItsLastFrame() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        LiveFeed feed = window.LiveFeed!;
        RunUntil(() => window.RightPanel.ImageSize == s_liveSize && LevelsInRow(window.RightPanel) > 2);
        window.LeftPanel.Zoom = 3;
        Rect view = window.RightPanel.PaintRect;

        window.FilterChoice.SelectedValue = ImageFilter.CannyEdges;
        RunUntil(() => LevelsInRow(window.RightPanel) == 2);
        window.LiveFeed.Should().BeSameAs(feed);

        window.LiveSwitch.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
        window.FilterChoice.SelectedValue = ImageFilter.Grey;

        window.RightPanel.ImageSize.Should().Be(s_liveSize);
        LevelsInRow(window.RightPanel).Should().BeGreaterThan(2);
        window.RightPanel.PaintRect.Should().Be(view);
    });


    [TestMethod]
    public Task Live_SwitchedOffAtOnce_StillShowsAFrame() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        window.LiveSwitch.IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        window.LeftPanel.ImageSize.Should().Be(s_liveSize);
        window.FilterChoice.SelectedValue = ImageFilter.CannyEdges;
        LevelsInRow(window.RightPanel).Should().Be(2);
    });


    [TestMethod]
    public Task Live_BeforeTheFirstFrameIsShown_StillDescribesTheFile() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_16UC1, 0, 1000, 4095));
        string title = window.OriginalTitle.Text!;
        string hint = window.PaletteHint.Text!;

        window.LiveSwitch.IsChecked = true; // No frame can be shown until this thread is free.

        window.OriginalTitle.Text.Should().Be(title);
        window.PaletteHint.Text.Should().Be(hint);
        StatusOverLeftPanel(window).Should().Contain("(stretched to 8 bits)");

        RunUntil(() => window.OriginalTitle.Text == "Live (8-bit colour)");
        window.LeftPanel.ImageSize.Should().Be(s_liveSize);
        window.PaletteHint.Text.Should().Contain("only the right panel");
        StatusOverLeftPanel(window).Should().StartWith("Original").And.NotContain("stretched");
    });


    [TestMethod]
    public Task Live_ThatFailsBeforeItsFirstFrame_LeavesTheFileInPlace() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_16UC1, 0, 1000, 4095));
        string title = window.OriginalTitle.Text!;
        window.CreateLiveBackground = () => throw new InvalidOperationException("no camera");

        window.LiveSwitch.IsChecked = true;
        window.FilterChoice.SelectedValue = ImageFilter.Grey;
        RunUntil(() => window.LiveSwitch.IsChecked == false);

        window.ErrorText.Text.Should().Contain("no camera");
        window.LiveFeed.Should().BeNull();
        window.OriginalTitle.Text.Should().Be(title);
        StatusOverLeftPanel(window).Should().Contain("Grey 62 (stretched to 8 bits)");
        window.RightPanel.TryGetPixel(1, 1, out PixelValue filtered).Should().BeTrue();
        filtered.Red.Should().Be(62, "the filter chosen meanwhile applies to the file");
    });


    [TestMethod]
    public Task Live_SwitchedOffStraightAfterAFilterChange_ShowsTheNewFilter() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        RunUntil(() => window.RightPanel.ImageSize == s_liveSize && LevelsInRow(window.RightPanel) > 2);

        window.FilterChoice.SelectedValue = ImageFilter.CannyEdges;
        window.LiveSwitch.IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        LevelsInRow(window.RightPanel).Should().Be(2);
    });


    [TestMethod]
    public Task Live_SwitchedOff_KeepsTheBrightnessOfTheFilteredFrame() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        RunUntil(() => window.RightPanel.ImageSize == s_liveSize);
        using var filtered = new Mat();
        ImageFilters.Apply(window.LiveFeed!.Stop(), ImageFilter.DistanceFromEdges, filtered, steadyScale: true);

        window.LiveSwitch.IsChecked = false;
        Dispatcher.UIThread.RunJobs();

        SampleRow(window.RightPanel).Select(value => value.Red).Should()
            .Equal(Enumerable.Range(0, filtered.Width).Select(x => filtered.At<byte>(filtered.Height / 2, x)));
    });


    [TestMethod]
    public Task ShowStill_ThatFails_LeavesLiveModeRunning() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        LiveFeed feed = window.LiveFeed!;
        RunUntil(() => window.LeftPanel.ImageSize == s_liveSize);
        string title = window.OriginalTitle.Text!;
        using var file = new ImageFile(new Mat(2, 3, MatType.CV_8UC2, Scalar.All(0)), "two channels", IsStretched: true);

        Action act = () => window.ShowStill("bad.tif", file); // The filters do not take two channels.

        act.Should().Throw<Exception>();
        window.LiveFeed.Should().BeSameAs(feed);
        feed.IsRunning.Should().BeTrue();
        window.LiveSwitch.IsChecked.Should().BeTrue();
        window.OriginalTitle.Text.Should().Be(title);
        window.LeftPanel.ImageSize.Should().Be(s_liveSize);
        StatusOverLeftPanel(window).Should().NotContain("stretched");
    });


    [TestMethod]
    public Task ShowStill_ThatFails_KeepsTheImageAndItsFilter() => OnWindow(window =>
    {
        string title = window.OriginalTitle.Text!;
        using var file = new ImageFile(new Mat(2, 3, MatType.CV_8UC2, Scalar.All(0)), "two channels", IsStretched: true);

        Action act = () => window.ShowStill("bad.tif", file);

        act.Should().Throw<Exception>();
        window.OriginalTitle.Text.Should().Be(title);
        StatusOverLeftPanel(window).Should().NotContain("stretched");
        window.FilterChoice.SelectedValue = ImageFilter.CannyEdges;
        window.RightPanel.ImageSize.Should().Be(s_testImageSize);
        LevelsInRow(window.RightPanel).Should().Be(2);
    });


    [TestMethod]
    public Task Overlays_SwitchedOff_AreNotDrawn() => OnWindow(window =>
    {
        window.OverlaySwitch.IsChecked.Should().BeTrue();
        window.LeftPanel.Overlays.Enabled.Should().BeTrue();
        byte[] on = LeftPanelFrame(window);

        window.OverlaySwitch.IsChecked = false;

        window.LeftPanel.Overlays.Enabled.Should().BeFalse();
        LeftPanelFrame(window).AsSpan().SequenceEqual(on).Should().BeFalse();
    });


    [TestMethod]
    public Task OpacitySlider_FadesTheOverlays() => OnWindow(window =>
    {
        window.OpacitySlider.Value.Should().Be(1);
        window.OpacitySlider.IsEnabled.Should().BeTrue();
        byte[] solid = LeftPanelFrame(window);

        window.OpacitySlider.Value = 0.4;

        window.LeftPanel.Overlays.Opacity.Should().Be(0.4);
        LeftPanelFrame(window).AsSpan().SequenceEqual(solid).Should().BeFalse();

        window.OverlaySwitch.IsChecked = false;
        window.OpacitySlider.IsEnabled.Should().BeFalse();
    });


    [TestMethod]
    public Task Live_OverlaysFollowTheBall() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        LiveFeed feed = window.LiveFeed!;
        RunUntil(() => window.LeftPanel.ImageSize == s_liveSize);
        feed.Stop(); // Only the feed: live mode is still on, so the overlays are the worker's own.
        Dispatcher.UIThread.RunJobs();

        ShouldMarkTheBall(window, feed);
    });


    [TestMethod]
    public Task Live_ThatFailsAfterDrawingAFrame_MarksTheBallInThatFrame() => OnWindow(window =>
    {
        window.LiveSwitch.IsChecked = true;
        LiveFeed feed = window.LiveFeed!;
        RunUntil(() => window.LeftPanel.ImageSize == s_liveSize);

        feed.Filter = (ImageFilter)(-1); // Fails between drawing the next frame and passing it on.
        RunUntil(() => window.LiveSwitch.IsChecked == false);

        window.ErrorBar.IsVisible.Should().BeTrue();
        ShouldMarkTheBall(window, feed);
    });


    [TestMethod]
    [DataRow(false, DisplayName = "After the test image")]
    [DataRow(true, DisplayName = "After live mode")]
    public Task OpenedFile_ClearsTheTestImagesOverlays(bool fromLive) => OnWindow(async window =>
    {
        if (fromLive)
        {
            window.LiveSwitch.IsChecked = true;
            RunUntil(() => window.LeftPanel.ImageSize == s_liveSize);
        }

        await OpenTiffAsync(window, Tiff(MatType.CV_8UC1, 10, 77, 200));
        byte[] on = LeftPanelFrame(window);
        window.OverlaySwitch.IsChecked = false;

        LeftPanelFrame(window).AsSpan().SequenceEqual(on).Should().BeTrue("neither shapes nor text should be left");
    });


    [TestMethod]
    public Task HooksSwitch_DrawsTheGrid() => OnWindow(window =>
    {
        window.HooksSwitch.IsChecked.Should().BeFalse();
        byte[] off = LeftPanelFrame(window);

        window.HooksSwitch.IsChecked = true;
        LeftPanelFrame(window).AsSpan().SequenceEqual(off).Should().BeFalse();

        window.HooksSwitch.IsChecked = false;
        LeftPanelFrame(window).AsSpan().SequenceEqual(off).Should().BeTrue();
    });


    [TestMethod]
    public Task SaveAsync_WritesAPngOfTheImageAndItsOverlays() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_8UC1, 10, 77, 200));
        window.PaletteChoice.SelectedValue = GreyscalePaletteMode.Standard; // The palette is saved too.
        window.LeftPanel.Overlays.AddRectangle(
            new System.Drawing.RectangleF(2, 0, 1, 2), System.Drawing.Color.Lime, fillColor: System.Drawing.Color.Lime);
        var file = new MemoryStream();

        await window.SaveAsync(() => Task.FromResult<Stream>(file));

        window.ErrorBar.IsVisible.Should().BeFalse(window.ErrorText.Text);
        byte[] content = file.ToArray();
        content.Take(4).Should().Equal(0x89, (byte)'P', (byte)'N', (byte)'G');
        using Mat saved = Cv2.ImDecode(content, ImreadModes.Color);
        new Size(saved.Width, saved.Height).Should().Be(window.LeftPanel.ImageSize);
        saved.At<Vec3b>(1, 1).Should().Be(new Vec3b(77, 77, 77));
        saved.At<Vec3b>(1, 2).Should().Be(new Vec3b(0, 255, 0), "the overlay covers the last column");
        window.SaveButton.IsEnabled.Should().BeTrue();
    });


    [TestMethod]
    public Task SaveAsync_ThatFails_ShowsTheError() => OnWindow(async window =>
    {
        await OpenTiffAsync(window, Tiff(MatType.CV_8UC1, 10, 77, 200));

        await window.SaveAsync(() => throw new UnauthorizedAccessException("no permission"));

        window.ErrorBar.IsVisible.Should().BeTrue();
        window.ErrorText.Text.Should().Contain("Could not save").And.Contain("no permission");
        window.SaveButton.IsEnabled.Should().BeTrue();
    });


    [TestMethod]
    public Task MouseModeChoice_SetsTheLeftPanelsMode() => OnWindow(window =>
    {
        window.LeftPanel.MouseMode.Should().Be(ImageMouseMode.None);
        window.MouseModeChoice.SelectedValue.Should().Be(ImageMouseMode.None);

        foreach (ImageMouseMode mode in Enum.GetValues<ImageMouseMode>().Reverse())
        {
            window.MouseModeChoice.SelectedValue = mode;
            window.LeftPanel.MouseMode.Should().Be(mode);
        }

        foreach (ImageMouseMode mode in Enum.GetValues<ImageMouseMode>().Reverse())
        {
            window.LeftPanel.MouseMode = mode;
            window.MouseModeChoice.SelectedValue.Should().Be(mode);
        }

        window.RightPanel.MouseMode.Should().Be(ImageMouseMode.None);
    });


    [TestMethod]
    public Task MouseModeChoice_ChosenFromTheList_FocusesThePanel() => OnWindow(window =>
    {
        Click(window, window.MouseModeChoice);
        window.MouseModeChoice.IsDropDownOpen.Should().BeTrue();
        window.LeftPanel.IsFocused.Should().BeFalse();

        Click(window, window.MouseModeChoice.ContainerFromIndex((int)ImageMouseMode.Region)!);

        window.MouseModeChoice.IsDropDownOpen.Should().BeFalse();
        window.LeftPanel.MouseMode.Should().Be(ImageMouseMode.Region);
        window.LeftPanel.IsFocused.Should().BeTrue();
    });


    [TestMethod]
    public Task LockSelectionSwitch_AndShowSelectionSwitch_ApplyToEveryTool() => OnWindow(window =>
    {
        BitmapDisplayPanel panel = window.LeftPanel;
        SelectionTool[] tools = [panel.RegionTool, panel.LineTool, panel.PointsTool];
        window.LockSelectionSwitch.IsChecked.Should().BeFalse();
        window.ShowSelectionSwitch.IsChecked.Should().BeTrue();

        window.LockSelectionSwitch.IsChecked = true;
        window.ShowSelectionSwitch.IsChecked = false;
        tools.Should().OnlyContain(tool => tool.IsLocked && !tool.IsVisible);

        window.LockSelectionSwitch.IsChecked = false;
        window.ShowSelectionSwitch.IsChecked = true;
        tools.Should().OnlyContain(tool => !tool.IsLocked && tool.IsVisible);
    });


    [TestMethod]
    public Task ClearSelectionButton_ClearsTheActiveTool() => OnWindow(window =>
    {
        BitmapDisplayPanel panel = window.LeftPanel;
        panel.RegionTool.Region = new(10, 20, 30, 40);
        panel.LineTool.Line = new(new(10, 10), new(40, 50));
        panel.PointsTool.Points = [new(10, 10)];
        window.ClearSelectionButton.IsEnabled.Should().BeFalse("the mode is None");

        window.MouseModeChoice.SelectedValue = ImageMouseMode.Line;
        Click(window, window.ClearSelectionButton);
        panel.LineTool.Line.Should().BeNull();
        panel.RegionTool.Region.Should().NotBeNull();
        panel.PointsTool.Points.Should().HaveCount(1);

        window.MouseModeChoice.SelectedValue = ImageMouseMode.Region;
        Click(window, window.ClearSelectionButton);
        panel.RegionTool.Region.Should().BeNull();
        panel.PointsTool.Points.Should().HaveCount(1);

        window.MouseModeChoice.SelectedValue = ImageMouseMode.Points;
        Click(window, window.ClearSelectionButton);
        panel.PointsTool.Points.Should().BeEmpty();

        window.MouseModeChoice.SelectedValue = ImageMouseMode.Custom;
        window.ClearSelectionButton.IsEnabled.Should().BeFalse("the mode is Custom");
    });


    [TestMethod]
    public Task StatusLine_DescribesTheSelection() => OnWindow(async window =>
    {
        await OpenBlackSquareAsync(window);
        BitmapDisplayPanel panel = window.LeftPanel;
        panel.PointsTool.Points = [new(5, 5), new(95, 5), new(95, 95)];
        window.StatusText.Text.Should().NotContain("points", "no tool is in use");

        window.MouseModeChoice.SelectedValue = ImageMouseMode.Region;
        Press(window, 10, 20);
        MoveHeld(window, 30, 30);
        MoveHeld(window, 40, 60);
        panel.RegionTool.Region.Should().BeNull("the drag has not ended");
        window.StatusText.Text.Should().EndWith("Region X 10, Y 20, 30 × 40");
        Release(window, 40, 60);
        window.StatusText.Text.Should().EndWith("Region X 10, Y 20, 30 × 40");

        // Moved by its middle, then given up.
        Press(window, 25, 40);
        MoveHeld(window, 35, 40);
        window.StatusText.Text.Should().EndWith("Region X 20, Y 20, 30 × 40");
        window.KeyPress(Key.Escape, RawInputModifiers.LeftMouseButton, PhysicalKey.Escape, null);
        window.StatusText.Text.Should().EndWith("Region X 10, Y 20, 30 × 40");
        Release(window, 35, 40);

        // Set in code during a drag, which ends it.
        Press(window, 25, 40);
        MoveHeld(window, 35, 40);
        panel.RegionTool.Region = new(1, 2, 3, 4);
        window.StatusText.Text.Should().EndWith("Region X 1, Y 2, 3 × 4");
        Release(window, 35, 40);

        window.MouseModeChoice.SelectedValue = ImageMouseMode.Line;
        window.StatusText.Text.Should().NotContain("Region").And.NotContain("Line");
        Press(window, 10, 10);
        MoveHeld(window, 40, 50);
        window.StatusText.Text.Should().EndWith("Line 50 px");
        Release(window, 40, 50);
        window.StatusText.Text.Should().EndWith("Line 50 px");

        window.MouseModeChoice.SelectedValue = ImageMouseMode.Points;
        window.StatusText.Text.Should().EndWith("3 points");
        Press(window, 50, 50);
        window.StatusText.Text.Should().EndWith("4 points", "the press adds one");
        Release(window, 50, 50);
        panel.PointsTool.Points = [new(5, 5)];
        window.StatusText.Text.Should().EndWith("1 point");
    });


    [TestMethod]
    public Task CustomMode_DragDrawsACircle() => OnWindow(async window =>
    {
        await OpenBlackSquareAsync(window);
        window.MouseModeChoice.SelectedValue = ImageMouseMode.Custom;
        byte[] before = LeftPanelFrame(window);
        Rect view = window.LeftPanel.PaintRect;

        Press(window, 50, 50);
        MoveHeld(window, 60, 50);
        MoveHeld(window, 70, 50);

        // The pointer is on the edge, so the far side is as far from the press the other way.
        IsLit(window, 70, 50).Should().BeTrue();
        IsLit(window, 30, 50).Should().BeTrue();
        IsLit(window, 50, 30).Should().BeTrue();
        IsLit(window, 50, 50).Should().BeFalse();
        IsLit(window, 60, 50).Should().BeFalse("only the last circle is drawn");
        window.LeftPanel.PaintRect.Should().Be(view);

        Release(window, 70, 50);
        LeftPanelFrame(window).AsSpan().SequenceEqual(before).Should().BeTrue("the circle goes when the drag ends");

        // A drag that ends without a release.
        Press(window, 50, 50);
        MoveHeld(window, 70, 50);
        IsLit(window, 30, 50).Should().BeTrue();
        window.MouseModeChoice.SelectedValue = ImageMouseMode.None;
        IsLit(window, 30, 50).Should().BeFalse();
        Release(window, 70, 50);

        // A drag for the view.
        window.MouseModeChoice.SelectedValue = ImageMouseMode.Custom;
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
        Press(window, 50, 50);
        window.MouseMove(OnImage(window, 50, 50) + new Point(20, 0), RawInputModifiers.LeftMouseButton);
        window.LeftPanel.PaintRect.Should().NotBe(view, "the view was panned");
        IsLit(window, 50, 50).Should().BeFalse();
        IsLit(window, 45, 50).Should().BeFalse();
        window.MouseUp(OnImage(window, 50, 50), MouseButton.Left);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
    });


    private static Task OnWindow(Action<MainWindow> test) => OnWindow(window =>
    {
        test(window);
        return Task.CompletedTask;
    });


    private static Task OnWindow(Func<MainWindow, Task> test) => HeadlessTestSession.RunAsync(async () =>
    {
        // The test application has no theme, and without one the controls have no templates. Other
        // tests rely on that, so it is taken out again.
        var theme = new FluentTheme();
        Application.Current!.Styles.Add(theme);

        try
        {
            var window = new MainWindow();
            window.Show();
            Dispatcher.UIThread.RunJobs();

            try
            {
                await test(window);
            }
            finally
            {
                window.Close();
                Dispatcher.UIThread.RunJobs();
            }
        }
        finally
        {
            Application.Current.Styles.Remove(theme);
        }
    });


    /// <summary>
    /// Shows a black image, 100 pixels square.
    /// </summary>
    private static async Task OpenBlackSquareAsync(MainWindow window)
    {
        using var black = new Mat(100, 100, MatType.CV_8UC3, Scalar.All(0));
        await OpenTiffAsync(window, Encode(black));
        Dispatcher.UIThread.RunJobs();
    }


    /// <summary>
    /// Where a position on the left panel's image is in the window.
    /// </summary>
    private static Point OnImage(MainWindow window, float x, float y) => window.LeftPanel.TranslatePoint(
        window.LeftPanel.MapImageToDisplay(new System.Drawing.PointF(x, y), DisplayPixelAlign.TopLeft), window)!.Value;


    private static void Press(MainWindow window, float x, float y)
    {
        window.MouseMove(OnImage(window, x, y));
        window.MouseDown(OnImage(window, x, y), MouseButton.Left);
    }


    private static void MoveHeld(MainWindow window, float x, float y) =>
        window.MouseMove(OnImage(window, x, y), RawInputModifiers.LeftMouseButton);


    private static void Release(MainWindow window, float x, float y) =>
        window.MouseUp(OnImage(window, x, y), MouseButton.Left);


    private static void Click(MainWindow window, Control control)
    {
        Dispatcher.UIThread.RunJobs(); // It may have just been shown or enabled.
        Point centre = CentreOf(control, window);
        window.MouseMove(centre);
        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }


    /// <summary>
    /// Whether something is drawn at a position on a black image.
    /// </summary>
    private static bool IsLit(MainWindow window, float x, float y)
    {
        Dispatcher.UIThread.RunJobs();
        Point position = OnImage(window, x, y);
        using WriteableBitmap frame = window.CaptureRenderedFrame()!;
        byte[] pixel = ReadPixels(frame, new PixelRect((int)position.X, (int)position.Y, 1, 1));
        return pixel.Take(3).Any(level => level > 100);
    }


    private static Point CentreOf(Control control, Visual relativeTo) =>
        control.TranslatePoint(new Rect(control.Bounds.Size).Center, relativeTo)!.Value;


    /// <summary>
    /// Runs the UI thread's jobs until a condition is met.
    /// </summary>
    private static void RunUntil(Func<bool> condition)
    {
        var clock = Stopwatch.StartNew();

        while (!condition())
        {
            clock.Elapsed.Should().BeLessThan(s_timeout, "the condition should be met by then");
            Dispatcher.UIThread.RunJobs();
            Thread.Yield();
        }
    }


    /// <summary>
    /// Reads pixels across the middle row, which the moving shapes of a live frame cross.
    /// </summary>
    private static PixelValue[] SampleRow(BitmapDisplayPanel panel) =>
        [.. Enumerable.Range(0, panel.ImageSize.Width).Select(x =>
        {
            panel.TryGetPixel(x, panel.ImageSize.Height / 2, out PixelValue value);
            return value;
        })];


    /// <summary>
    /// Checks that the left panel shows the feed's last frame, with an arm of the crosshair on the ball in it.
    /// </summary>
    private static void ShouldMarkTheBall(MainWindow window, LiveFeed feed)
    {
        // The arms are six units beyond the centre of the ball, which is plain white.
        int x = feed.BallCentre.X + 6;
        int y = feed.BallCentre.Y;
        window.LeftPanel.TryGetPixel(x, y, out PixelValue alone).Should().BeTrue();
        alone.Should().Be(new PixelValue(PixelFormat.Bgr24, 255, 255, 255, 255));

        using Bitmap image = window.LeftPanel.RenderImageWithOverlays()!;
        byte[] pixel = ReadPixels(image, new PixelRect(x, y, 1, 1));
        pixel.Should().NotEqual([255, 255, 255, 255]);
    }


    /// <summary>
    /// Captures what the left panel shows on screen.
    /// </summary>
    private static byte[] LeftPanelFrame(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        Point corner = window.LeftPanel.TranslatePoint(default, window)!.Value;
        var area = new Rect(corner, window.LeftPanel.Bounds.Size);
        using WriteableBitmap frame = window.CaptureRenderedFrame()!;

        return ReadPixels(frame, PixelRect.FromRect(area.Deflate(1), 1));
    }


    private static byte[] ReadPixels(Bitmap bitmap, PixelRect area)
    {
        byte[] pixels = new byte[area.Width * area.Height * 4];
        GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);

        try
        {
            bitmap.CopyPixels(area, handle.AddrOfPinnedObject(), pixels.Length, area.Width * 4);
        }
        finally
        {
            handle.Free();
        }

        return pixels;
    }


    /// <summary>
    /// Makes a grey TIFF file, two rows high, with these values in each row.
    /// </summary>
    private static byte[] Tiff(MatType type, params double[] values)
    {
        using var wide = new Mat(2, values.Length, MatType.CV_64FC1);

        for (int x = 0; x < values.Length; x++)
        {
            wide.Set(0, x, values[x]);
            wide.Set(1, x, values[x]);
        }

        using var image = new Mat();
        wide.ConvertTo(image, type);
        return Encode(image);
    }


    private static byte[] Encode(Mat image)
    {
        Cv2.ImEncode(".tiff", image, out byte[] file);
        return file;
    }


    private static async Task OpenTiffAsync(MainWindow window, byte[] file)
    {
        await window.OpenFileAsync("test.tif", () => Task.FromResult<Stream>(new MemoryStream(file)));
        window.ErrorBar.IsVisible.Should().BeFalse(window.ErrorText.Text);
    }


    private static PixelValue LeftPixel(MainWindow window, int x)
    {
        window.LeftPanel.TryGetPixel(x, 1, out PixelValue value).Should().BeTrue();
        return value;
    }


    private static void ShouldShowGrey(MainWindow window, params int[] expected)
    {
        window.LeftPanel.ImageSize.Should().Be(new Size(expected.Length, 2));
        Enumerable.Range(0, expected.Length).Select(x => LeftPixel(window, x)).Should()
            .Equal(expected.Select(level => new PixelValue(PixelFormat.Gray8, (byte)level, (byte)level, (byte)level, 255)));
    }


    /// <summary>
    /// Reads the status line with the pointer in the middle of the left panel's image.
    /// </summary>
    private static string StatusOverLeftPanel(MainWindow window) => StatusOver(window, window.LeftPanel);


    private static string StatusOver(MainWindow window, BitmapDisplayPanel panel)
    {
        window.MouseMove(CentreOf(panel, window));
        return window.StatusText.Text!;
    }


    private static int LevelsInRow(BitmapDisplayPanel panel) => SampleRow(panel).Distinct().Count();
}

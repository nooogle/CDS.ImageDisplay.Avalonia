using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using AwesomeAssertions;
using CDS.ImageDisplay.Demo;
using CDS.ImageDisplay.Display;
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
        window.StatusText.Text.Should().StartWith("Edges").And.Contain("Grey ");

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
        window.PaletteHint.Text.Should().StartWith("Palettes apply to both images");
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
}

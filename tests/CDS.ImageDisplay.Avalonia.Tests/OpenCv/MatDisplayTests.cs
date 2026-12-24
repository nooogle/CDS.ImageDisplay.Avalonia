using System.Runtime.ExceptionServices;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;
using CDS.ImageDisplay.Tests.Display;
using OpenCvSharp;
using Color = System.Drawing.Color;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Tests.OpenCv;

/// <summary>
/// Tests for showing an OpenCV <see cref="Mat"/> on a <see cref="BitmapDisplayPanel"/>.
/// </summary>
[TestClass]
[TestCategory("OpenCv")]
public sealed class MatDisplayTests
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(10);


    [TestMethod]
    [DataRow(1, 77, 77, 77, DisplayName = "CV_8UC1")]
    [DataRow(3, 200, 20, 10, DisplayName = "CV_8UC3")]
    [DataRow(4, 200, 20, 10, DisplayName = "CV_8UC4")]
    public Task SetImage_SupportedType_ShowsItsColour(int channels, int red, int green, int blue) => OnPanel(host =>
    {
        Scalar value = channels == 1 ? new Scalar(77) : new Scalar(10, 20, 200, 255);
        using var mat = new Mat(50, 100, MatType.CV_8UC(channels), value);

        host.Panel.SetImage(mat);
        host.Settle();

        host.Panel.ImageSize.Should().Be(new Size(100, 50));
        host.FramePixel(100, 100).Should().Be(Color.FromArgb(255, red, green, blue));
    });


    [TestMethod]
    public Task SetImage_SubMat_ShowsOnlyTheRegion() => OnPanel(host =>
    {
        // Red everywhere but the region, so reading outside it or shearing the rows would show.
        using var parent = new Mat(80, 160, MatType.CV_8UC3, new Scalar(0, 0, 255));
        using var region = new Mat(parent, new Rect(30, 20, 100, 50));
        region.SetTo(new Scalar(10, 200, 30));
        region.IsContinuous().Should().BeFalse();

        host.Panel.SetImage(region);
        host.Settle();

        host.Panel.ImageSize.Should().Be(new Size(100, 50));
        Color expected = Color.FromArgb(255, 30, 200, 10);

        // The image is fitted at zoom 2, covering (0, 50) to (200, 150).
        foreach ((int x, int y) in new[] { (1, 51), (198, 51), (100, 100), (1, 148), (198, 148) })
        {
            host.FramePixel(x, y).Should().Be(expected, "the pixel at {0}, {1} is inside the region", x, y);
        }
    });


    [TestMethod]
    public Task SetImage_OneDimensionalMat_ShowsOneRow() => OnPanel(host =>
    {
        using var mat = new Mat([5], MatType.CV_8UC1, new Scalar(200));

        host.Panel.SetImage(mat);
        host.Settle();

        host.Panel.ImageSize.Should().Be(new Size(5, 1));
        host.FramePixel(100, 100).Should().Be(Color.FromArgb(255, 200, 200, 200));
    });


    [TestMethod]
    public Task SetImage_OneRowSubMat_ShowsOnlyTheRegion() => OnPanel(host =>
    {
        using var parent = new Mat(10, 160, MatType.CV_8UC3, new Scalar(0, 0, 255));
        using var region = new Mat(parent, new Rect(30, 4, 100, 1));
        region.SetTo(new Scalar(10, 200, 30));

        host.Panel.SetImage(region);
        host.Settle();

        host.Panel.ImageSize.Should().Be(new Size(100, 1));
        Color expected = Color.FromArgb(255, 30, 200, 10);

        // The image is fitted at zoom 2, covering (0, 99) to (200, 101).
        foreach ((int x, int y) in new[] { (1, 99), (100, 100), (198, 100) })
        {
            host.FramePixel(x, y).Should().Be(expected, "the pixel at {0}, {1} is inside the region", x, y);
        }
    });


    [TestMethod]
    public Task SetImage_MatDisposedStraightAfter_StillShows() => OnPanel(host =>
    {
        OnWorker(() =>
        {
            using var mat = new Mat(50, 100, MatType.CV_8UC1, new Scalar(200));
            host.Panel.SetImage(mat);
            mat.SetTo(new Scalar(0));
        });

        host.Settle();

        host.FramePixel(100, 100).Should().Be(Color.FromArgb(255, 200, 200, 200));
    });


    [TestMethod]
    [DataRow(false, "CV_16UC1", DisplayName = "CV_16UC1")]
    [DataRow(true, "CV_32FC1", DisplayName = "CV_32FC1")]
    public Task SetImage_UnsupportedType_Throws(bool floating, string typeName) => OnPanel(host =>
    {
        using var previous = new Mat(50, 100, MatType.CV_8UC1, new Scalar(77));
        host.Panel.SetImage(previous);
        using var mat = new Mat(20, 30, floating ? MatType.CV_32FC1 : MatType.CV_16UC1, new Scalar(1));

        Action act = () => host.Panel.SetImage(mat);

        act.Should().Throw<NotSupportedException>()
            .WithMessage($"*CV_8UC1, CV_8UC3 and CV_8UC4*{typeName}*");
        host.Settle();
        host.Panel.ImageSize.Should().Be(new Size(100, 50));
        host.FramePixel(100, 100).Should().Be(Color.FromArgb(255, 77, 77, 77));
    });


    [TestMethod]
    public Task SetImage_MoreThanTwoDimensions_Throws() => OnPanel(host =>
    {
        using var previous = new Mat(50, 100, MatType.CV_8UC1, new Scalar(77));
        host.Panel.SetImage(previous);
        using var mat = new Mat([4, 5, 6], MatType.CV_8UC1, new Scalar(1));

        Action act = () => host.Panel.SetImage(mat);

        act.Should().Throw<NotSupportedException>().WithMessage("*3 dimensions*");
        host.Settle();
        host.Panel.ImageSize.Should().Be(new Size(100, 50));
        host.FramePixel(100, 100).Should().Be(Color.FromArgb(255, 77, 77, 77));
    });


    [TestMethod]
    [DataRow(false, DisplayName = "null")]
    [DataRow(true, DisplayName = "Empty")]
    public Task SetImage_NullOrEmpty_ClearsTheImage(bool empty) => OnPanel(host =>
    {
        using var previous = new Mat(50, 100, MatType.CV_8UC1, new Scalar(77));
        host.Panel.SetImage(previous);
        using var emptyMat = new Mat();

        host.Panel.SetImage(empty ? emptyMat : (Mat?)null);
        host.Settle();

        host.Panel.ImageSize.Should().Be(Size.Empty);
    });


    [TestMethod]
    public void SetImage_NullPanel_Throws()
    {
        BitmapDisplayPanel? panel = null;

        Action act = () => panel!.SetImage((Mat?)null);

        act.Should().Throw<ArgumentNullException>().WithParameterName("panel");
    }


    // A 200 × 200 window at scale 1, in which a 100 × 50 image is fitted at zoom 2.
    private static Task OnPanel(Action<PanelHost> test) => HeadlessTestSession.RunAsync(() =>
    {
        using var host = new PanelHost(200, 200, 1);
        test(host);
        return Task.CompletedTask;
    });


    // Joins without running dispatcher jobs, so the image is still waiting when this returns.
    private static void OnWorker(Action action)
    {
        ExceptionDispatchInfo? error = null;

        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                error = ExceptionDispatchInfo.Capture(exception);
            }
        })
        { IsBackground = true };

        thread.Start();
        thread.Join(s_timeout).Should().BeTrue("a worker must not wait for the UI thread");
        error?.Throw();
    }
}

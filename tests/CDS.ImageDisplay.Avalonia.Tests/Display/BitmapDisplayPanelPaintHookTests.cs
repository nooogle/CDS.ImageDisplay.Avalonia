using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// Tests of <see cref="BitmapDisplayPanel.PaintUnder"/> and <see cref="BitmapDisplayPanel.PaintOver"/>.
/// </summary>
[TestClass]
[TestCategory("BitmapDisplayPanel")]
public sealed class BitmapDisplayPanelPaintHookTests
{
    private const byte Grey = 128;


    [TestMethod]
    public Task PaintUnder_IsBehindTheImage() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(200, 200, 1);
        host.Panel.Background = Brushes.Blue;
        SetGrey(host.Panel);
        host.Panel.PaintUnder += FillPanelRed;
        Repaint(host);

        ShouldBe(host.FramePixel(100, 20), Color.Red);
        ShouldBe(host.FramePixel(100, 100), Color.FromArgb(Grey, Grey, Grey));
    });


    [TestMethod]
    public Task PaintOver_IsInFrontOfTheImage() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(200, 200, 1);
        SetGrey(host.Panel);
        host.Panel.PaintOver += FillPanelRed;
        Repaint(host);

        ShouldBe(host.FramePixel(100, 20), Color.Red);
        ShouldBe(host.FramePixel(100, 100), Color.Red);
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task PaintOver_MappedPosition_LandsOnTheImage(double scale) => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(200, 200, scale);
        SetGrey(host.Panel);
        host.Panel.PaintOver += (sender, e) =>
        {
            var panel = (BitmapDisplayPanel)sender!;
            e.Context.FillRectangle(Brushes.Red, panel.MapImageToDisplay(new RectangleF(10, 10, 20, 20), DisplayPixelAlign.TopLeft));
        };
        Repaint(host);

        ShouldBe(PixelAt(11, 11), Color.Red);
        ShouldBe(PixelAt(29, 29), Color.Red);
        ShouldBe(PixelAt(8, 8), Color.FromArgb(Grey, Grey, Grey));
        ShouldBe(PixelAt(32, 32), Color.FromArgb(Grey, Grey, Grey));

        Color PixelAt(float x, float y)
        {
            Point point = host.Panel.MapImageToDisplay(new PointF(x, y), DisplayPixelAlign.TopLeft);
            return host.FramePixel((int)Math.Round(point.X * scale), (int)Math.Round(point.Y * scale));
        }
    });


    [TestMethod]
    public Task NoImage_BothHooksAreRaised() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(64, 64, 1);
        List<string> raised = [];
        host.Panel.PaintUnder += (sender, e) =>
        {
            raised.Add("under");
            FillPanelRed(sender, e);
        };
        host.Panel.PaintOver += (_, _) => raised.Add("over");

        Repaint(host);
        Color pixel = host.FramePixel(32, 32);

        raised.Should().Equal("under", "over");
        pixel.R.Should().BeOneOf([0x30, 0x58], "the hatch is drawn over PaintUnder");
    });


    [TestMethod]
    [DataRow(false, true)]
    [DataRow(false, false)]
    [DataRow(true, true)]
    [DataRow(true, false)]
    public Task PaintOver_OutsideThePanel_IsClipped(bool under, bool clipToBounds) => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel { Width = 100, HorizontalAlignment = HorizontalAlignment.Left, ClipToBounds = clipToBounds };
        using var host = new PanelHost(panel, 200, 100, 1);
        EventHandler<PanelPaintEventArgs> handler = (_, e) => e.Context.FillRectangle(Brushes.Red, new Rect(0, 0, 200, 100));
        if (under) { panel.PaintUnder += handler; } else { panel.PaintOver += handler; }
        // Row 10 is above the fitted image, so PaintUnder shows there.
        SetGrey(panel);
        Repaint(host);

        panel.Bounds.Should().Be(new Rect(0, 0, 100, 100));
        ShouldBe(host.FramePixel(50, 10), Color.Red);
        host.FramePixel(150, 10).ToArgb().Should().NotBe(Color.Red.ToArgb());
        host.FramePixel(150, 50).ToArgb().Should().NotBe(Color.Red.ToArgb());
    });


    private static Task OnHeadlessThread(Action test) => HeadlessTestSession.RunAsync(() =>
    {
        test();
        return Task.CompletedTask;
    });


    private static void FillPanelRed(object? sender, PanelPaintEventArgs e) =>
        e.Context.FillRectangle(Brushes.Red, new Rect(((BitmapDisplayPanel)sender!).Bounds.Size));


    private static void Repaint(PanelHost host)
    {
        host.Panel.InvalidateVisual();
        host.Settle();
    }


    /// <summary>Sets a grey 100×50 image, which in a square panel covers the middle half.</summary>
    private static void SetGrey(BitmapDisplayPanel panel)
    {
        byte[] pixels = new byte[100 * 50];
        Array.Fill(pixels, Grey);
        using var source = new BufferImageSource(pixels, offset: 0, width: 100, height: 50, stride: 100, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    // Named colours differ from Color.FromArgb by name, so compare the values.
    private static void ShouldBe(Color actual, Color expected) =>
        actual.ToArgb().Should().Be(expected.ToArgb(), "{0} was expected", expected);
}

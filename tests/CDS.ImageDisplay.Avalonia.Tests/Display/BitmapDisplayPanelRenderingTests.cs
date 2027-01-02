using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// Tests of the pixels that a <see cref="BitmapDisplayPanel"/> draws.
/// </summary>
[TestClass]
[TestCategory("BitmapDisplayPanel")]
public sealed class BitmapDisplayPanelRenderingTests
{
    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task ActualSize_Checkerboard_IsPixelExact(double scale) => OnHeadlessThread(() =>
    {
        // 120 units is 120, 180 or 240 physical pixels, so a 60×40 image starts on a whole one.
        const int width = 60;
        const int height = 40;
        using var host = new PanelHost(120, 120, scale);
        host.Panel.DisplayMode = BitmapDisplayMode.ActualSizeCentred;

        SetCheckerboard(host.Panel, width, height);
        host.Settle();

        int left = (int)Math.Round(host.Panel.PaintRect.X * scale);
        int top = (int)Math.Round(host.Panel.PaintRect.Y * scale);
        left.Should().Be((int)((120 * scale) - width) / 2);
        top.Should().Be((int)((120 * scale) - height) / 2);

        int wrong = 0;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte level = CheckerboardLevel(x, y);
                if (host.FramePixel(left + x, top + y) != Color.FromArgb(255, level, level, level)) { wrong++; }
            }
        }

        wrong.Should().Be(0);
    });


    [TestMethod]
    [DataRow(121, 1.0)]
    [DataRow(123, 1.5)]
    [DataRow(134, 1.5)]
    public Task ActualSize_CentredOnHalfAPixel_ShowsEveryImagePixelOnce(int panelSize, double scale) => OnHeadlessThread(() =>
    {
        const int width = 60;
        const int height = 40;
        using var host = new PanelHost(panelSize, panelSize, scale);
        host.Panel.Background = Brushes.Red;
        host.Panel.DisplayMode = BitmapDisplayMode.ActualSizeCentred;

        SetCheckerboard(host.Panel, width, height);
        host.Settle();

        double left = host.Panel.PaintRect.X * scale;
        double top = host.Panel.PaintRect.Y * scale;
        int centre = (int)Math.Round(panelSize * scale / 2);
        int[] columns = [.. Enumerable.Range((int)left - 2, width + 5).Where(x => IsImage(host.FramePixel(x, centre)))];
        int[] rows = [.. Enumerable.Range((int)top - 2, height + 5).Where(y => IsImage(host.FramePixel(centre, y)))];

        columns.Should().HaveCount(width);
        rows.Should().HaveCount(height);
        left.Should().BeApproximately(columns[0], 0.001, "PaintRect says where the image is drawn");
        top.Should().BeApproximately(rows[0], 0.001);
        (host.Panel.PaintRect.Right * scale).Should().BeApproximately(columns[^1] + 1, 0.001);
        (host.Panel.PaintRect.Bottom * scale).Should().BeApproximately(rows[^1] + 1, 0.001);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                byte level = CheckerboardLevel(x, y);
                ShouldBe(host.FramePixel(columns[0] + x, rows[0] + y), Color.FromArgb(level, level, level));
            }
        }

        // Anything blended with the red background is neither black nor white.
        static bool IsImage(Color pixel) => pixel.R == pixel.G && pixel.G == pixel.B;
    });


    [TestMethod]
    [DataRow(121, 1.0)]
    [DataRow(123, 1.5)]
    public Task ActualSize_CentredOnHalfAPixel_MappingAgreesWithTheFrame(int panelSize, double scale) => OnHeadlessThread(() =>
    {
        const int width = 60;
        const int height = 40;
        using var host = new PanelHost(panelSize, panelSize, scale);
        host.Panel.DisplayMode = BitmapDisplayMode.ActualSizeCentred;
        SetCheckerboard(host.Panel, width, height);
        host.Settle();

        int left = (int)Math.Round(host.Panel.PaintRect.X * scale, MidpointRounding.AwayFromZero);
        int top = (int)Math.Round(host.Panel.PaintRect.Y * scale, MidpointRounding.AwayFromZero);
        int wrong = 0;

        // One pixel in from the edges, so that every pixel read belongs to the image.
        for (int y = top + 1; y < top + height - 1; y++)
        {
            for (int x = left + 1; x < left + width - 1; x++)
            {
                System.Drawing.PointF image = host.Panel.MapDisplayToImage(new Point((x + 0.5) / scale, (y + 0.5) / scale));

                // The pointer is at the middle of a drawn pixel, so it must map to the middle of an
                // image pixel, and that pixel must be the one drawn there. Neighbours in a row or
                // column differ in colour.
                bool isMiddle = Math.Abs(image.X - Math.Floor(image.X) - 0.5) < 0.01 && Math.Abs(image.Y - Math.Floor(image.Y) - 0.5) < 0.01;
                byte level = CheckerboardLevel((int)Math.Floor(image.X), (int)Math.Floor(image.Y));
                if (!isMiddle || host.FramePixel(x, y).R != level) { wrong++; }
            }
        }

        wrong.Should().Be(0);
    });


    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public Task Reduced_Checkerboard_IsSmoothed(bool smooth) => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(200, 200, 1);
        host.Panel.SmoothWhenReduced = smooth;
        SetCheckerboard(host.Panel, 200, 200);

        host.Panel.Zoom = 0.5;
        host.Settle();

        host.Panel.PaintRect.Should().Be(new Rect(50, 50, 100, 100));
        int[] levels = [.. from y in Enumerable.Range(50, 100) from x in Enumerable.Range(50, 100) select (int)host.FramePixel(x, y).R];

        if (smooth)
        {
            levels.Should().OnlyContain(level => level >= 64 && level <= 191);
        }
        else
        {
            levels.Should().OnlyContain(level => level == 0 || level == 255);
        }
    });


    [TestMethod]
    public Task PaletteChanged_RepaintsTheSameImage() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 100, 1);
        SetGrey(host.Panel, 255);
        host.Settle();
        ShouldBe(host.FramePixel(50, 50), Color.White);

        host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.HighlightSaturated;
        host.Settle();

        ShouldBe(host.FramePixel(50, 50), Color.Red);
    });


    [TestMethod]
    public Task CustomPalette_NotSet_ShowsStandard() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 100, 1);
        SetGrey(host.Panel, 77);

        host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.Custom;
        host.Settle();

        host.Panel.EffectiveGreyscalePalette.Should().BeSameAs(GreyscalePalette.ForMode(GreyscalePaletteMode.Standard));
        ShouldBe(host.FramePixel(50, 50), Color.FromArgb(77, 77, 77));
    });


    [TestMethod]
    public Task CustomPalette_IsShownOnlyInCustomMode() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 100, 1);
        SetGrey(host.Panel, 77);

        host.Panel.CustomGreyscalePalette = GreyscalePalette.FromStops([0, 255], [Color.Lime, Color.Lime]);
        host.Settle();
        ShouldBe(host.FramePixel(50, 50), Color.FromArgb(77, 77, 77));

        host.Panel.GreyscalePaletteMode = GreyscalePaletteMode.Custom;
        host.Settle();
        ShouldBe(host.FramePixel(50, 50), Color.Lime);

        host.Panel.CustomGreyscalePalette = GreyscalePalette.FromStops([0, 255], [Color.Blue, Color.Blue]);
        host.Settle();
        ShouldBe(host.FramePixel(50, 50), Color.Blue);
    });


    [TestMethod]
    public Task SameSizeImage_RepaintsTheNewPixels() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 100, 1);
        SetGrey(host.Panel, 77);
        host.Settle();
        ShouldBe(host.FramePixel(50, 50), Color.FromArgb(77, 77, 77));

        SetGrey(host.Panel, 200);
        host.Settle();

        ShouldBe(host.FramePixel(50, 50), Color.FromArgb(200, 200, 200));
    });


    [TestMethod]
    [DataRow(1.0)]
    [DataRow(1.25)]
    [DataRow(1.5)]
    [DataRow(2.0)]
    public Task NoImage_ShowsTheDefaultPattern(double scale) => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(160, 160, scale);

        ShouldShowThePattern(host, scale, (_, _) => true);
    });


    [TestMethod]
    public Task Image_IsSurroundedByTheDefaultPattern() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 200, 1);
        SetGrey(host.Panel, 77);
        host.Settle();

        ShouldBe(host.FramePixel(50, 100), Color.FromArgb(77, 77, 77));
        ShouldShowThePattern(host, 1, (_, y) => y is < 49 or > 150);
    });


    [TestMethod]
    public Task ClearImage_ShowsTheDefaultPatternAgain() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(64, 64, 1);
        SetGrey(host.Panel, 255);
        host.Settle();
        ShouldBe(host.FramePixel(32, 32), Color.White);

        host.Panel.ClearImage();
        host.Settle();

        ShouldShowThePattern(host, 1, (_, _) => true);
    });


    [TestMethod]
    public Task DefaultPattern_TintsEachSquareInTurn() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(64, 64, 1);

        ShouldBe(host.FramePixel(4, 4), Color.FromArgb(0xE4, 0xDC, 0xE0));
        ShouldBe(host.FramePixel(12, 4), Color.FromArgb(0xE6, 0xE7, 0xE9));
        ShouldBe(host.FramePixel(20, 4), Color.FromArgb(0xE2, 0xE0, 0xDA));
        ShouldBe(host.FramePixel(36, 4), Color.FromArgb(0xD9, 0xE0, 0xDF));
        ShouldBe(host.FramePixel(52, 4), Color.FromArgb(0xD8, 0xDF, 0xE5));
    });


    [TestMethod]
    public Task Background_NoImage_FillsThePanel() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(64, 64, 1);
        host.Panel.Background = Brushes.Red;
        host.Settle();

        Color[] frame = [.. from y in Enumerable.Range(0, 64) from x in Enumerable.Range(0, 64) select host.FramePixel(x, y)];

        frame.Should().OnlyContain(pixel => pixel.ToArgb() == Color.Red.ToArgb());
    });


    [TestMethod]
    public Task Background_FillsTheAreaRoundTheImage() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 200, 1);
        host.Panel.Background = Brushes.Red;
        SetGrey(host.Panel, 77);
        host.Settle();

        ShouldBe(host.FramePixel(50, 10), Color.Red);
        ShouldBe(host.FramePixel(50, 100), Color.FromArgb(77, 77, 77));
    });


    [TestMethod]
    public Task Background_TransparentOrNull_StillReceivesInput() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 200, 1);
        SetGrey(host.Panel, 77);
        host.Settle();
        host.Window.InputHitTest(new Point(50, 10)).Should().BeSameAs(host.Panel);

        host.Panel.Background = null;
        host.Settle();

        host.FramePixel(50, 10);
        host.Window.InputHitTest(new Point(50, 10)).Should().BeSameAs(host.Panel);
    });


    [TestMethod]
    public Task SetImage_AvaloniaBitmap_ShowsItsColours() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(100, 100, 1);
        using WriteableBitmap red = CreateRedRgba(10, 10);

        host.Panel.SetImage(red);
        host.Settle();

        ShouldBe(host.FramePixel(50, 50), Color.Red);
        host.Panel.TryGetPixel(5, 5, out PixelValue value).Should().BeTrue();
        value.Should().Be(new PixelValue(PixelFormat.Bgra32, 0, 0, 255, 255));

        host.Panel.SetImage((Bitmap?)null);
        host.Panel.ImageSize.IsEmpty.Should().BeTrue();
    });


    // Every pixel that isOutsideImage picks, at any screen scaling.
    private static void ShouldShowThePattern(PanelHost host, double scale, Func<int, int, bool> isOutsideImage)
    {
        int width = (int)(host.Window.Width * scale);
        int height = (int)(host.Window.Height * scale);
        int wrong = 0;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!isOutsideImage(x, y)) { continue; }

                int column = (int)(x / scale / SoftCheckerBackground.SquareSize);
                int row = (int)(y / scale / SoftCheckerBackground.SquareSize);
                uint expected = SoftCheckerBackground.GetSquareColour(column, row).ToUInt32();

                if (unchecked((uint)host.FramePixel(x, y).ToArgb()) != expected) { wrong++; }
            }
        }

        wrong.Should().Be(0);
    }


    private static Task OnHeadlessThread(Action test) => HeadlessTestSession.RunAsync(() =>
    {
        test();
        return Task.CompletedTask;
    });


    private static byte CheckerboardLevel(int x, int y) => (x + y) % 2 == 0 ? (byte)0 : (byte)255;


    private static void SetCheckerboard(BitmapDisplayPanel panel, int width, int height)
    {
        byte[] pixels = [.. from y in Enumerable.Range(0, height) from x in Enumerable.Range(0, width) select CheckerboardLevel(x, y)];
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    /// <summary>Sets a 10×10 image of one grey level, which fills a square panel.</summary>
    private static void SetGrey(BitmapDisplayPanel panel, byte level)
    {
        byte[] pixels = new byte[100];
        Array.Fill(pixels, level);
        using var source = new BufferImageSource(pixels, offset: 0, width: 10, height: 10, stride: 10, PixelFormat.Gray8);
        panel.SetImage(source);
    }


    private static WriteableBitmap CreateRedRgba(int width, int height)
    {
        var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), PixelFormats.Rgba8888, AlphaFormat.Unpremul);
        byte[] row = [.. Enumerable.Repeat(new byte[] { 255, 0, 0, 255 }, width).SelectMany(pixel => pixel)];
        using ILockedFramebuffer frame = bitmap.Lock();

        for (int y = 0; y < height; y++)
        {
            Marshal.Copy(row, 0, frame.Address + (y * frame.RowBytes), row.Length);
        }

        return bitmap;
    }


    // Named colours differ from Color.FromArgb by name, so compare the values.
    private static void ShouldBe(Color actual, Color expected) =>
        actual.ToArgb().Should().Be(expected.ToArgb(), "{0} was expected", expected);
}

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.Tests.Display;
using Color = System.Drawing.Color;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using PointF = System.Drawing.PointF;
using RectangleF = System.Drawing.RectangleF;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Tests.Overlays;

[TestClass]
public class RenderImageWithOverlaysTests
{
    private static readonly Color s_red = Color.FromArgb(255, 255, 0, 0);


    [TestMethod]
    public Task NoOverlays_IsPixelExact() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        byte[] pixels = DistinctPixels(7, 5);
        SetImage(panel, pixels, 7, 5, PixelFormat.Bgra32);

        using Bitmap result = Render(panel);

        Assert.AreEqual(new PixelSize(7, 5), result.PixelSize);
        Assert.AreEqual(new Vector(96, 96), result.Dpi);
        CollectionAssert.AreEqual(pixels, ReadBgra(result));
    });


    [TestMethod]
    public Task PartlyTransparentPixels_AreWithinOneLevelWhenPremultiplied() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        byte[] pixels = DistinctPixels(64, 4);
        for (int i = 0; i < pixels.Length / 4; i++) { pixels[(i * 4) + 3] = (byte)i; }
        SetImage(panel, pixels, 64, 4, PixelFormat.Bgra32);

        using Bitmap result = Render(panel);
        byte[] actual = ReadBgra(result);

        for (int i = 0; i < pixels.Length; i += 4)
        {
            Assert.AreEqual(pixels[i + 3], actual[i + 3], $"Alpha of pixel {i / 4}.");

            for (int channel = 0; channel < 3; channel++)
            {
                double expected = pixels[i + channel] * pixels[i + 3] / 255.0;
                double premultiplied = actual[i + channel] * actual[i + 3] / 255.0;
                Assert.AreEqual(expected, premultiplied, 1.0, $"Channel {channel} of pixel {i / 4}.");
            }
        }
    });


    [TestMethod]
    public Task GreyImage_IncludesThePalette() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel { GreyscalePaletteMode = GreyscalePaletteMode.HighlightSaturated };
        SetGrey(panel, 4, 3, 255);

        using Bitmap result = Render(panel);

        Assert.AreEqual(s_red, Pixel(result, 0, 0));
        Assert.AreEqual(s_red, Pixel(result, 3, 2));
    });


    [TestMethod]
    public Task Shapes_IgnoreZoomPanAndScreenScale() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(200, 200, 2);
        BitmapDisplayPanel panel = host.Panel;
        SetGrey(panel, 100, 100, 0);
        panel.Zoom = 5;
        host.Settle();
        Rect before = panel.PaintRect;
        host.Window.MouseDown(new Point(100, 100), MouseButton.Left);
        host.Window.MouseMove(new Point(130, 80), RawInputModifiers.LeftMouseButton);
        host.Window.MouseUp(new Point(130, 80), MouseButton.Left);
        host.Settle();
        Rect paintRect = panel.PaintRect;
        Assert.AreNotEqual(before.Position, paintRect.Position, "The view was not panned.");
        panel.Overlays.AddRectangle(new RectangleF(20, 20, 10, 10));

        using Bitmap result = Render(panel);
        host.Settle();

        Assert.AreEqual(new PixelSize(100, 100), result.PixelSize);
        foreach (int edge in new[] { 20, 30 })
        {
            Assert.AreEqual(Color.FromArgb(255, 0, 0, 0), Pixel(result, edge - 1, 25));
            Assert.AreEqual(s_red, Pixel(result, edge, 25));
            Assert.AreEqual(Color.FromArgb(255, 0, 0, 0), Pixel(result, edge + 1, 25));
        }

        Assert.AreEqual(paintRect, panel.PaintRect);
        Assert.AreEqual(5, panel.Zoom);
    });


    [TestMethod]
    public Task ScaleFactor_AppliesToShapes() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel { MapImageToDisplayScaleFactor = 0.5f };
        SetGrey(panel, 200, 100, 0);
        panel.Overlays.AddRectangle(new RectangleF(100, 50, 40, 40));

        using Bitmap result = Render(panel);

        // The rectangle is at (50, 25), 20 × 20.
        Assert.AreEqual(s_red, Pixel(result, 50, 35));
        Assert.AreEqual(s_red, Pixel(result, 60, 25));
        Assert.AreEqual(s_red, Pixel(result, 70, 35));
        Assert.AreEqual(Color.FromArgb(255, 0, 0, 0), Pixel(result, 49, 35));
        Assert.AreEqual(Color.FromArgb(255, 0, 0, 0), Pixel(result, 51, 35));
    });


    [TestMethod]
    public Task TextPanelAndPaintHooks_AreLeftOut() => OnHeadlessThread(() =>
    {
        using var host = new PanelHost(200, 200, 1);
        BitmapDisplayPanel panel = host.Panel;
        SetGrey(panel, 100, 100, 7);
        int hooksRaised = 0;
        void Fill(object? sender, PanelPaintEventArgs e)
        {
            hooksRaised++;
            e.Context.FillRectangle(Brushes.Lime, new Rect(0, 0, 200, 200));
        }

        panel.PaintUnder += Fill;
        panel.PaintOver += Fill;
        panel.Overlays.TextPanel.AddText("Caption");
        host.Settle();
        host.FramePixel(0, 0); // Renders, so the hooks are known to work.
        int raisedByPanel = hooksRaised;
        Assert.AreNotEqual(0, raisedByPanel);

        using Bitmap result = Render(panel);

        Assert.AreEqual(raisedByPanel, hooksRaised);
        AssertAll(result, Color.FromArgb(255, 7, 7, 7));
    });


    [TestMethod]
    public Task EnabledFalse_LeavesOutShapes() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        SetGrey(panel, 20, 20, 7);
        panel.Overlays.AddRectangle(new RectangleF(2, 2, 10, 10), fillColor: Color.Lime);
        panel.Overlays.Enabled = false;

        using Bitmap result = Render(panel);

        AssertAll(result, Color.FromArgb(255, 7, 7, 7));
    });


    [TestMethod]
    public Task Opacity_AppliesToShapes() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        SetGrey(panel, 20, 20, 0);
        panel.Overlays.AddRectangle(new RectangleF(-5, -5, 30, 30), fillColor: Color.Lime);
        panel.Overlays.Opacity = 0;

        using Bitmap hidden = Render(panel);
        AssertAll(hidden, Color.FromArgb(255, 0, 0, 0));

        panel.Overlays.Opacity = 1;

        using Bitmap shown = Render(panel);
        AssertAll(shown, Color.FromArgb(255, 0, 255, 0));
    });



    [TestMethod]
    public Task Text_HasNoColouredFringes() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        SetGrey(panel, 120, 40, 90);
        panel.Overlays.AddText("Wavy lines 123", new PointF(2, 2), Color.White, fontSize: 16);

        using Bitmap result = Render(panel);
        byte[] pixels = ReadBgra(result);

        bool hasText = false;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            Assert.AreEqual(pixels[i], pixels[i + 1], $"Pixel {i / 4} is coloured.");
            Assert.AreEqual(pixels[i], pixels[i + 2], $"Pixel {i / 4} is coloured.");
            hasText |= pixels[i] > 90;
        }

        Assert.IsTrue(hasText, "No text was drawn.");
    });


    [TestMethod]
    public Task Result_AfterTheNextImage_IsUnchanged() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        SetGrey(panel, 8, 6, 40);
        using Bitmap result = Render(panel);

        // The same size, so the panel's bitmap is rewritten in place.
        SetGrey(panel, 8, 6, 200);

        AssertAll(result, Color.FromArgb(255, 40, 40, 40));
    });


    [TestMethod]
    public Task ImageWaitingFromAWorker_IsLeftWaiting() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        SetGrey(panel, 8, 6, 40);
        int sizeChanges = 0;
        panel.ImageSizeChanged += (_, _) => sizeChanges++;

        // Joined without running dispatcher jobs, so the UI thread has not yet applied the image. A thread of
        // its own, because waiting for a task can run it here.
        var worker = new Thread(() => SetGrey(panel, 5, 4, 200));
        worker.Start();
        worker.Join();

        using Bitmap result = Render(panel);

        Assert.AreEqual(new PixelSize(8, 6), result.PixelSize);
        AssertAll(result, Color.FromArgb(255, 40, 40, 40));
        Assert.AreEqual(new Size(8, 6), panel.ImageSize);
        Assert.AreEqual(0, sizeChanges);
    });


    [TestMethod]
    public Task NoImage_ReturnsNull() => OnHeadlessThread(() =>
    {
        var panel = new BitmapDisplayPanel();
        panel.Overlays.AddRectangle(new RectangleF(2, 2, 10, 10));
        Assert.IsNull(panel.RenderImageWithOverlays());

        SetGrey(panel, 4, 4, 0);
        panel.ClearImage();
        Assert.IsNull(panel.RenderImageWithOverlays());
    });


    [TestMethod]
    public Task FromWorker_Throws() => HeadlessTestSession.RunAsync(async () =>
    {
        var panel = new BitmapDisplayPanel();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => Task.Run(() => panel.RenderImageWithOverlays()));
    });


    private static Task OnHeadlessThread(Action test) => HeadlessTestSession.RunAsync(() =>
    {
        test();
        return Task.CompletedTask;
    });


    private static Bitmap Render(BitmapDisplayPanel panel)
    {
        Bitmap? result = panel.RenderImageWithOverlays();
        Assert.IsNotNull(result);
        return result;
    }


    private static void SetImage(BitmapDisplayPanel panel, byte[] pixels, int width, int height, PixelFormat format)
    {
        using var source = new BufferImageSource(pixels, 0, width, height, pixels.Length / height, format);
        panel.SetImage(source);
    }


    private static void SetGrey(BitmapDisplayPanel panel, int width, int height, byte level)
    {
        var pixels = new byte[width * height];
        Array.Fill(pixels, level);
        SetImage(panel, pixels, width, height, PixelFormat.Gray8);
    }


    // Opaque Bgra32 pixels, no two alike.
    private static byte[] DistinctPixels(int width, int height)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            pixels[i * 4] = (byte)(i * 7);
            pixels[(i * 4) + 1] = (byte)(255 - i);
            pixels[(i * 4) + 2] = (byte)((i * 3) + 11);
            pixels[(i * 4) + 3] = byte.MaxValue;
        }

        return pixels;
    }


    // The pixels as packed, unpremultiplied BGRA.
    private static byte[] ReadBgra(Bitmap bitmap)
    {
        PixelSize size = bitmap.PixelSize;
        var pixels = new byte[size.Width * size.Height * 4];
        GCHandle handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try
        {
            using var buffer = new LockedFramebuffer(
                handle.AddrOfPinnedObject(), size, size.Width * 4, bitmap.Dpi, PixelFormats.Bgra8888, AlphaFormat.Unpremul, null);
            bitmap.CopyPixels(buffer);
        }
        finally
        {
            handle.Free();
        }

        return pixels;
    }


    private static Color Pixel(Bitmap bitmap, int x, int y)
    {
        byte[] pixels = ReadBgra(bitmap);
        int offset = ((y * bitmap.PixelSize.Width) + x) * 4;
        return Color.FromArgb(pixels[offset + 3], pixels[offset + 2], pixels[offset + 1], pixels[offset]);
    }


    private static void AssertAll(Bitmap bitmap, Color expected)
    {
        byte[] pixels = ReadBgra(bitmap);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            Assert.AreEqual(expected, Color.FromArgb(pixels[i + 3], pixels[i + 2], pixels[i + 1], pixels[i]), $"Pixel {i / 4}.");
        }
    }
}

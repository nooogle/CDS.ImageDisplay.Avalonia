using System.Runtime.InteropServices;
using AwesomeAssertions;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CDS.ImageDisplay.Display;
using PixelFormat = CDS.ImageDisplay.Display.PixelFormat;
using Size = System.Drawing.Size;

namespace CDS.ImageDisplay.Tests.Display;

/// <summary>
/// Tests for <see cref="ImageBuffer"/>: copying sources of any stride, palettes and pixel readout.
/// </summary>
[TestClass]
[TestCategory("ImageBuffer")]
public sealed class ImageBufferTests
{
    [TestMethod]
    public Task SetImage_UnpaddedGreyscaleStride_CopiesEveryRow() => OnHeadlessThread(() =>
    {
        const int width = 5;
        const int height = 3;
        byte[] pixels = CreatePattern(width * height);
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.SetImage(source);

        ReadBitmap(buffer).Should().Equal(GreyAsBgra(pixels));
    });


    [TestMethod]
    public Task SetImage_UnpaddedColourStride_CopiesEveryRow() => OnHeadlessThread(() =>
    {
        const int width = 5;
        const int height = 4;
        const int rowBytes = width * 3;
        byte[] pixels = CreatePattern(rowBytes * height);
        using var source = new BufferImageSource(pixels, offset: 0, width, height, stride: rowBytes, PixelFormat.Bgr24);
        var buffer = new ImageBuffer();

        buffer.SetImage(source);

        ReadBitmap(buffer).Should().Equal(BgrAsBgra(pixels));
    });


    [TestMethod]
    public Task SetImage_ViewIntoWiderBuffer_CopiesOnlyTheView() => OnHeadlessThread(() =>
    {
        const int parentWidth = 10;
        const int parentHeight = 6;
        const int x = 3;
        const int y = 2;
        const int width = 4;
        const int height = 3;
        byte[] parent = CreatePattern(parentWidth * parentHeight);
        using var source = new BufferImageSource(parent, offset: (y * parentWidth) + x, width, height, stride: parentWidth, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.SetImage(source);

        byte[] expected = [.. Enumerable.Range(0, height).SelectMany(row => parent.Skip(((y + row) * parentWidth) + x).Take(width))];
        ReadBitmap(buffer).Should().Equal(GreyAsBgra(expected));
    });


    [TestMethod]
    public Task SetImage_ViewEndingAtItsLastPixel_CopiesOnlyTheView() => OnHeadlessThread(() =>
    {
        // The parent buffer stops at the view's last pixel, so there is no full stride to read
        // for the last row.
        const int parentStride = 8;
        const int x = 3;
        const int width = 5;
        const int height = 3;
        byte[] parent = CreatePattern((parentStride * (height - 1)) + x + width);
        using var source = new BufferImageSource(parent, offset: x, width, height, stride: parentStride, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.SetImage(source);

        byte[] expected = [.. Enumerable.Range(0, height).SelectMany(row => parent.Skip((row * parentStride) + x).Take(width))];
        ReadBitmap(buffer).Should().Equal(GreyAsBgra(expected));
    });


    [TestMethod]
    public Task SetImage_NegativeStride_CopiesRowsBottomUp() => OnHeadlessThread(() =>
    {
        const int width = 4;
        const int height = 3;
        byte[] pixels = CreatePattern(width * height);
        using var source = new BufferImageSource(pixels, offset: width * (height - 1), width, height, stride: -width, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.SetImage(source);

        byte[] expected = [.. Enumerable.Range(0, height).Reverse().SelectMany(row => pixels.Skip(row * width).Take(width))];
        ReadBitmap(buffer).Should().Equal(GreyAsBgra(expected));
    });


    [TestMethod]
    public Task SetImage_SecondFrameWithDifferentStride_ReusesTheBitmap() => OnHeadlessThread(() =>
    {
        const int width = 5;
        const int height = 2;
        byte[] first = CreatePattern(8 * height);
        byte[] second = CreatePattern(width * height, seed: 100);
        using var firstSource = new BufferImageSource(first, offset: 0, width, height, stride: 8, PixelFormat.Gray8);
        using var secondSource = new BufferImageSource(second, offset: 0, width, height, stride: width, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.SetImage(firstSource);
        WriteableBitmap? bitmap = buffer.Bitmap;
        buffer.SetImage(secondSource);

        buffer.Bitmap.Should().BeSameAs(bitmap);
        ReadBitmap(buffer).Should().Equal(GreyAsBgra(second));
    });


    [TestMethod]
    public Task SetImage_ZeroHeight_DropsTheImage() => OnHeadlessThread(() =>
    {
        byte[] pixels = CreatePattern(16);
        using var image = new BufferImageSource(pixels, offset: 0, width: 4, height: 4, stride: 4, PixelFormat.Gray8);
        using var empty = new BufferImageSource(pixels, offset: 0, width: 4, height: 0, stride: 4, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.SetImage(image);
        buffer.SetImage(empty);

        buffer.Bitmap.Should().BeNull();
        buffer.Size.Should().Be(Size.Empty);
    });


    [TestMethod]
    public Task SetImage_Null_DropsTheImage() => OnHeadlessThread(() =>
    {
        using var image = new BufferImageSource([1, 2], offset: 0, width: 2, height: 1, stride: 2, PixelFormat.Gray8);
        var buffer = new ImageBuffer();
        buffer.SetImage(image);
        buffer.Size.Should().Be(new Size(2, 1));

        buffer.SetImage(null);

        buffer.Bitmap.Should().BeNull();
        buffer.Size.Should().Be(Size.Empty);
    });


    [TestMethod]
    public Task SetImage_Bgr24_IsOpaque() => OnHeadlessThread(() =>
    {
        using var source = new BufferImageSource([10, 20, 200], offset: 0, width: 1, height: 1, stride: 3, PixelFormat.Bgr24);
        var buffer = new ImageBuffer();

        buffer.SetImage(source);

        ReadBitmap(buffer).Should().Equal(10, 20, 200, 255);
    });


    [TestMethod]
    public Task SetImage_Bgra32_KeepsAlphaUnpremultiplied() => OnHeadlessThread(() =>
    {
        byte[] pixels = [10, 20, 200, 128, 1, 2, 3, 0];
        using var source = new BufferImageSource(pixels, offset: 0, width: 1, height: 2, stride: 4, PixelFormat.Bgra32);
        var buffer = new ImageBuffer();

        buffer.SetImage(source);

        buffer.Bitmap!.AlphaFormat.Should().Be(AlphaFormat.Unpremul);
        ReadBitmap(buffer).Should().Equal(pixels);
        buffer.TryGetPixel(0, 0, out PixelValue value).Should().BeTrue();
        value.Should().Be(new PixelValue(PixelFormat.Bgra32, 10, 20, 200, 128));
    });


    [TestMethod]
    public Task SetImage_NewSize_ReplacesTheBitmap() => OnHeadlessThread(() =>
    {
        byte[] pixels = CreatePattern(6);
        using var first = new BufferImageSource(pixels, offset: 0, width: 2, height: 1, stride: 2, PixelFormat.Gray8);
        using var second = new BufferImageSource(pixels, offset: 0, width: 3, height: 2, stride: 3, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.SetImage(first);
        WriteableBitmap? bitmap = buffer.Bitmap;
        buffer.SetImage(second);

        buffer.Bitmap.Should().NotBeSameAs(bitmap);
        buffer.Size.Should().Be(new Size(3, 2));
        ReadBitmap(buffer).Should().Equal(GreyAsBgra(pixels));
    });


    [TestMethod]
    public Task SetImage_InvalidSource_ThrowsAndKeepsThePreviousImage() => OnHeadlessThread(() =>
    {
        using var good = new BufferImageSource([77, 88], offset: 0, width: 2, height: 1, stride: 2, PixelFormat.Gray8);
        using var bad = new BufferImageSource(new byte[12], offset: 0, width: 4, height: 1, stride: 4, PixelFormat.Bgr24);
        var buffer = new ImageBuffer();
        buffer.SetImage(good);

        var act = () => buffer.SetImage(bad);

        act.Should().Throw<ArgumentException>();
        buffer.Size.Should().Be(new Size(2, 1));
        ReadBitmap(buffer).Should().Equal(GreyAsBgra([77, 88]));
        buffer.TryGetPixel(1, 0, out PixelValue value).Should().BeTrue();
        value.Should().Be(new PixelValue(PixelFormat.Gray8, 88, 88, 88, 255));
    });


    [TestMethod]
    public Task SetImage_OnAWorkerThread_CanBeReadOnTheHeadlessThread() => HeadlessTestSession.RunAsync(async () =>
    {
        using var source = new BufferImageSource([42], offset: 0, width: 1, height: 1, stride: 1, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        await Task.Run(() => buffer.SetImage(source));

        ReadBitmap(buffer).Should().Equal(42, 42, 42, 255);
    });


    [TestMethod]
    public Task Palette_ChangedAfterSetImage_RedrawsWithoutTheSource() => OnHeadlessThread(() =>
    {
        byte[] pixels = [255];
        using var source = new BufferImageSource(pixels, offset: 0, width: 1, height: 1, stride: 1, PixelFormat.Gray8);
        var buffer = new ImageBuffer();
        buffer.SetImage(source);
        pixels[0] = 0;

        buffer.Palette = GreyscalePalette.ForMode(GreyscalePaletteMode.HighlightSaturated);

        ReadBitmap(buffer).Should().Equal(0, 0, 255, 255);
    });


    [TestMethod]
    public Task Palette_ChangedWhileShowingColour_LeavesThePixelsAlone() => OnHeadlessThread(() =>
    {
        // Same size, so the bitmap is reused and the greyscale copy must be forgotten.
        using var grey = new BufferImageSource([255], offset: 0, width: 1, height: 1, stride: 1, PixelFormat.Gray8);
        using var colour = new BufferImageSource([10, 20, 200], offset: 0, width: 1, height: 1, stride: 3, PixelFormat.Bgr24);
        var buffer = new ImageBuffer();
        buffer.SetImage(grey);
        buffer.SetImage(colour);

        buffer.Palette = GreyscalePalette.ForMode(GreyscalePaletteMode.Inverted);

        ReadBitmap(buffer).Should().Equal(10, 20, 200, 255);
        buffer.TryGetPixel(0, 0, out PixelValue value).Should().BeTrue();
        value.Should().Be(new PixelValue(PixelFormat.Bgr24, 10, 20, 200, 255));
    });


    [TestMethod]
    public void Palette_Null_ThrowsArgumentNullException()
    {
        var buffer = new ImageBuffer();

        var act = () => buffer.Palette = null!;

        act.Should().Throw<ArgumentNullException>();
    }


    [TestMethod]
    public Task TryGetPixel_Gray8WithPalette_ReturnsTheOriginalValue() => OnHeadlessThread(() =>
    {
        using var source = new BufferImageSource([77], offset: 0, width: 1, height: 1, stride: 1, PixelFormat.Gray8);
        var buffer = new ImageBuffer { Palette = GreyscalePalette.ForMode(GreyscalePaletteMode.Fire) };
        buffer.SetImage(source);

        buffer.TryGetPixel(0, 0, out PixelValue value).Should().BeTrue();

        value.Should().Be(new PixelValue(PixelFormat.Gray8, 77, 77, 77, 255));
    });


    [TestMethod]
    public Task TryGetPixel_OutsideImage_ReturnsFalse() => OnHeadlessThread(() =>
    {
        const int width = 3;
        const int height = 2;
        using var source = new BufferImageSource(CreatePattern(width * height), offset: 0, width, height, stride: width, PixelFormat.Gray8);
        var buffer = new ImageBuffer();

        buffer.TryGetPixel(0, 0, out _).Should().BeFalse("there is no image");

        buffer.SetImage(source);

        buffer.TryGetPixel(-1, 0, out _).Should().BeFalse();
        buffer.TryGetPixel(0, -1, out _).Should().BeFalse();
        buffer.TryGetPixel(width, 0, out _).Should().BeFalse();
        buffer.TryGetPixel(0, height, out _).Should().BeFalse();
    });


    [TestMethod]
    [DataRow(PixelFormat.Gray8, 3)]
    [DataRow(PixelFormat.Bgr24, 11)]
    [DataRow(PixelFormat.Bgra32, -15)]
    public void Validate_StrideShorterThanARow_ThrowsArgumentException(PixelFormat format, int stride)
    {
        using var source = new BufferImageSource(new byte[64], offset: 32, width: 4, height: 2, stride, format);

        var act = () => ImageBuffer.Validate(source);

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void Validate_UndefinedPixelFormat_ThrowsArgumentException()
    {
        using var source = new BufferImageSource(new byte[16], offset: 0, width: 2, height: 2, stride: 8, (PixelFormat)99);

        var act = () => ImageBuffer.Validate(source);

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void Validate_RowLongerThanIntCanHold_ThrowsArgumentException()
    {
        // width x 4 wraps to 4 in int arithmetic, which would let any stride through.
        using var source = new BufferImageSource(new byte[16], offset: 0, width: (1 << 30) + 1, height: 1, stride: 16, PixelFormat.Bgra32);

        var act = () => ImageBuffer.Validate(source);

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void Validate_MorePixelsThanABitmapCanHold_ThrowsArgumentException()
    {
        // Only the description is checked; no pixel is read.
        using var source = new BufferImageSource(new byte[16], offset: 0, width: 65536, height: 65536, stride: 65536, PixelFormat.Gray8);

        var act = () => ImageBuffer.Validate(source);

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void Validate_NullScan0_ThrowsArgumentException()
    {
        var act = () => ImageBuffer.Validate(new NullPointerImageSource());

        act.Should().Throw<ArgumentException>();
    }


    [TestMethod]
    public void Validate_Null_ThrowsArgumentNullException()
    {
        var act = () => ImageBuffer.Validate(null!);

        act.Should().Throw<ArgumentNullException>();
    }


    private static Task OnHeadlessThread(Action test) => HeadlessTestSession.RunAsync(() =>
    {
        test();
        return Task.CompletedTask;
    });


    private static byte[] CreatePattern(int length, int seed = 1) =>
        [.. Enumerable.Range(0, length).Select(i => (byte)((i * 7) + seed))];


    private static byte[] GreyAsBgra(byte[] grey) =>
        [.. grey.SelectMany(v => new byte[] { v, v, v, 255 })];


    private static byte[] BgrAsBgra(byte[] bgr) =>
        [.. bgr.Chunk(3).SelectMany(p => new byte[] { p[0], p[1], p[2], 255 })];


    private static byte[] ReadBitmap(ImageBuffer buffer)
    {
        using ILockedFramebuffer frame = buffer.Bitmap!.Lock();

        int rowBytes = frame.Size.Width * 4;
        var pixels = new byte[rowBytes * frame.Size.Height];

        for (int row = 0; row < frame.Size.Height; row++)
        {
            Marshal.Copy(frame.Address + (row * frame.RowBytes), pixels, row * rowBytes, rowBytes);
        }

        return pixels;
    }


    private sealed class NullPointerImageSource : IImageSource
    {
        public int Width => 1;

        public int Height => 1;

        public int Stride => 1;

        public IntPtr Scan0 => IntPtr.Zero;

        public PixelFormat PixelFormat => PixelFormat.Gray8;
    }
}

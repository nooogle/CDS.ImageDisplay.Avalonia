using System.Drawing;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using PixelSize = Avalonia.PixelSize;
using Vector = Avalonia.Vector;

namespace CDS.ImageDisplay.Display;

/// <summary>
/// Holds a copy of an image as a drawable BGRA bitmap, applying the greyscale palette to
/// <see cref="PixelFormat.Gray8"/> images.
/// </summary>
/// <remarks>
/// Nothing here depends on the UI thread, so one buffer can be filled on a worker thread while
/// another is drawn. An instance is not itself thread-safe: callers must not use it from two
/// threads at once.
/// </remarks>
internal sealed class ImageBuffer
{
    private const int BitmapBytesPerPixel = 4;

    private GreyscalePalette _palette = GreyscalePalette.ForMode(GreyscalePaletteMode.Standard);

    // The original grey levels, packed; null unless the image is Gray8.
    private byte[]? _grey;

    private PixelFormat _format;


    /// <summary>
    /// The image ready to draw, or <see langword="null"/> if there is no image. It is rewritten in
    /// place while the image size is unchanged.
    /// </summary>
    public WriteableBitmap? Bitmap { get; private set; }


    /// <summary>
    /// The size of the image, or <see cref="Size.Empty"/> if there is no image.
    /// </summary>
    public Size Size => Bitmap is null ? Size.Empty : new Size(Bitmap.PixelSize.Width, Bitmap.PixelSize.Height);


    /// <summary>
    /// The palette for <see cref="PixelFormat.Gray8"/> images. Changing it redraws such an image
    /// from the kept grey levels.
    /// </summary>
    public GreyscalePalette Palette
    {
        get => _palette;

        set
        {
            if (value is null) { throw new ArgumentNullException(nameof(value)); }
            if (ReferenceEquals(_palette, value)) { return; }

            _palette = value;

            if (Bitmap is not null && _grey is not null)
            {
                DrawGrey(Bitmap, _grey);
            }
        }
    }


    /// <summary>
    /// Copies an image into the buffer. The source is not used after this returns.
    /// </summary>
    /// <param name="source">
    /// The image, or <see langword="null"/> (or a source with no pixels) to clear the buffer.
    /// </param>
    /// <exception cref="ArgumentException">The source is invalid; the previous image is kept.</exception>
    public void SetImage(IImageSource? source)
    {
        if (source is null)
        {
            Clear();
            return;
        }

        Validate(source);

        int width = source.Width;
        int height = source.Height;

        if (!HasPixels(width, height))
        {
            Clear();
            return;
        }

        PixelFormat format = source.PixelFormat;
        bool sameSize = Bitmap is not null && Size == new Size(width, height);

        // Everything that can fail is allocated before the previous image is touched.
        byte[]? grey = format == PixelFormat.Gray8
            ? (sameSize ? _grey : null) ?? new byte[width * height]
            : null;

        WriteableBitmap bitmap = sameSize ? Bitmap! : CreateBitmap(width, height);

        switch (format)
        {
            case PixelFormat.Gray8:
                PackRows(source, grey!, width, height);
                DrawGrey(bitmap, grey!);
                break;

            case PixelFormat.Bgr24:
                DrawBgr24(source, bitmap);
                break;

            default:
                DrawBgra32(source, bitmap);
                break;
        }

        // Disposing only releases this reference: Avalonia reference-counts the pixels, so a
        // frame the renderer has already recorded keeps them alive until it is replaced.
        if (!sameSize)
        {
            Bitmap?.Dispose();
        }

        Bitmap = bitmap;
        _grey = grey;
        _format = format;
    }


    /// <summary>
    /// Throws if a source cannot be copied. A source with no pixels is valid: it clears the image.
    /// </summary>
    /// <param name="source">The source to check. No pixels are read.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The pixel format is undefined, the image is too large for a bitmap, the address is zero, or
    /// the stride is too short to hold a row of pixels.
    /// </exception>
    public static void Validate(IImageSource source)
    {
        if (source is null) { throw new ArgumentNullException(nameof(source)); }

        int width = source.Width;
        int height = source.Height;

        if (!HasPixels(width, height))
        {
            return;
        }

        int bytesPerPixel = source.PixelFormat switch
        {
            PixelFormat.Gray8 => 1,
            PixelFormat.Bgr24 => 3,
            PixelFormat.Bgra32 => 4,
            _ => throw new ArgumentException(
                $"The image source's pixel format ({source.PixelFormat}) is not supported.", nameof(source)),
        };

        // The bitmap's size in bytes has to fit in an int. This also keeps width × bytes per
        // pixel within range.
        if ((long)width * height > int.MaxValue / BitmapBytesPerPixel)
        {
            throw new ArgumentException($"The image ({width} × {height}) is too large to display.", nameof(source));
        }

        if (source.Scan0 == IntPtr.Zero)
        {
            throw new ArgumentException("The image source has no pixel data (Scan0 is zero).", nameof(source));
        }

        int rowBytes = width * bytesPerPixel;

        if (Math.Abs((long)source.Stride) < rowBytes)
        {
            throw new ArgumentException(
                $"The image source's stride ({source.Stride}) is shorter than one row of pixels ({rowBytes} bytes).",
                nameof(source));
        }
    }


    /// <summary>
    /// Reads one pixel of the image, as it was supplied.
    /// </summary>
    /// <param name="x">The column, from 0 at the left.</param>
    /// <param name="y">The row, from 0 at the top.</param>
    /// <param name="value">The pixel, or the default value if the result is <see langword="false"/>.</param>
    /// <returns><see langword="false"/> if there is no image or the position is outside it.</returns>
    public unsafe bool TryGetPixel(int x, int y, out PixelValue value)
    {
        value = default;

        if (Bitmap is null || x < 0 || y < 0 || x >= Bitmap.PixelSize.Width || y >= Bitmap.PixelSize.Height)
        {
            return false;
        }

        if (_grey is not null)
        {
            // The bitmap holds the palette's colours, so the grey level comes from the copy.
            byte level = _grey[(y * Bitmap.PixelSize.Width) + x];
            value = new PixelValue(_format, level, level, level, byte.MaxValue);
            return true;
        }

        using ILockedFramebuffer frame = Bitmap.Lock();
        byte* pixel = (byte*)frame.Address + ((long)y * frame.RowBytes) + ((long)x * BitmapBytesPerPixel);
        value = new PixelValue(_format, pixel[0], pixel[1], pixel[2], pixel[3]);
        return true;
    }


    private static bool HasPixels(int width, int height) => width > 0 && height > 0;


    private static WriteableBitmap CreateBitmap(int width, int height) => new(
        new PixelSize(width, height),
        new Vector(96, 96),
        PixelFormats.Bgra8888,
        AlphaFormat.Unpremul);


    // The three copies below go row by row and read only each row's pixels, so nothing past the
    // last pixel of the last row is touched.

    private static unsafe void PackRows(IImageSource source, byte[] packed, int width, int height)
    {
        byte* scan0 = (byte*)source.Scan0;
        int stride = source.Stride;

        fixed (byte* destination = packed)
        {
            for (int row = 0; row < height; row++)
            {
                Buffer.MemoryCopy(scan0 + ((long)row * stride), destination + ((long)row * width), width, width);
            }
        }
    }


    private static unsafe void DrawBgr24(IImageSource source, WriteableBitmap bitmap)
    {
        byte* scan0 = (byte*)source.Scan0;
        int stride = source.Stride;

        using ILockedFramebuffer frame = bitmap.Lock();

        for (int row = 0; row < frame.Size.Height; row++)
        {
            byte* from = scan0 + ((long)row * stride);
            byte* to = (byte*)frame.Address + ((long)row * frame.RowBytes);

            for (int column = 0; column < frame.Size.Width; column++, from += 3, to += BitmapBytesPerPixel)
            {
                to[0] = from[0];
                to[1] = from[1];
                to[2] = from[2];
                to[3] = byte.MaxValue;
            }
        }
    }


    private static unsafe void DrawBgra32(IImageSource source, WriteableBitmap bitmap)
    {
        byte* scan0 = (byte*)source.Scan0;
        int stride = source.Stride;

        using ILockedFramebuffer frame = bitmap.Lock();
        int rowBytes = frame.Size.Width * BitmapBytesPerPixel;

        for (int row = 0; row < frame.Size.Height; row++)
        {
            Buffer.MemoryCopy(
                scan0 + ((long)row * stride),
                (byte*)frame.Address + ((long)row * frame.RowBytes),
                rowBytes,
                rowBytes);
        }
    }


    private unsafe void DrawGrey(WriteableBitmap bitmap, byte[] grey)
    {
        ReadOnlySpan<uint> entries = _palette.Bgra32Entries;

        using ILockedFramebuffer frame = bitmap.Lock();
        int width = frame.Size.Width;

        for (int row = 0; row < frame.Size.Height; row++)
        {
            ReadOnlySpan<byte> from = grey.AsSpan(row * width, width);
            var to = new Span<uint>((byte*)frame.Address + ((long)row * frame.RowBytes), width);

            for (int column = 0; column < width; column++)
            {
                to[column] = entries[from[column]];
            }
        }
    }


    private void Clear()
    {
        Bitmap?.Dispose();
        Bitmap = null;
        _grey = null;
    }
}

namespace CDS.ImageDisplay.Display;

/// <summary>
/// The value of one image pixel, as it was supplied: a greyscale palette does not change it.
/// </summary>
/// <remarks>Read one with <see cref="BitmapDisplayPanel.TryGetPixel"/>.</remarks>
public readonly record struct PixelValue
{
    /// <summary>Creates a pixel value.</summary>
    // Internal, so that values for other pixel formats can be added without breaking apps.
    internal PixelValue(PixelFormat format, byte blue, byte green, byte red, byte alpha)
    {
        Format = format;
        Blue = blue;
        Green = green;
        Red = red;
        Alpha = alpha;
    }


    /// <summary>The pixel format of the image.</summary>
    public PixelFormat Format { get; }


    /// <summary>The blue channel, or the grey level of a <see cref="PixelFormat.Gray8"/> pixel.</summary>
    public byte Blue { get; }


    /// <summary>The green channel, or the grey level of a <see cref="PixelFormat.Gray8"/> pixel.</summary>
    public byte Green { get; }


    /// <summary>The red channel, or the grey level of a <see cref="PixelFormat.Gray8"/> pixel.</summary>
    public byte Red { get; }


    /// <summary>The alpha channel; 255 unless the image is <see cref="PixelFormat.Bgra32"/>.</summary>
    public byte Alpha { get; }
}
